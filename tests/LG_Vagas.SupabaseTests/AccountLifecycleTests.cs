using System.Text.Json;
using Npgsql;

public static class AccountLifecycleTests
{
    public static async Task RunAsync()
    {
        var raw = Environment.GetEnvironmentVariable("LGVAGAS_TEST_POSTGRES")!;
        if (new NpgsqlConnectionStringBuilder(raw).Host is not ("127.0.0.1" or "localhost")) throw new InvalidOperationException("Local fixtures only.");
        await using var connection = new NpgsqlConnection(raw);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        async Task<int> Sql(string sql) { await using var command = new NpgsqlCommand(sql, connection, transaction); return await command.ExecuteNonQueryAsync(); }
        async Task<T> Scalar<T>(string sql) { await using var command = new NpgsqlCommand(sql, connection, transaction); return (T)(await command.ExecuteScalarAsync())!; }
        var checks = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception("FAIL lifecycle: " + name); checks++; Console.WriteLine("PASS lifecycle: " + name); }
        async Task Denied(string sql, string state, string name)
        {
            await transaction.SaveAsync("expected_failure");
            try { await Sql(sql); throw new Exception("Unexpected success: " + name); }
            catch (PostgresException error) when (error.SqlState == state)
            { await transaction.RollbackAsync("expected_failure"); Check(true, name); }
        }
        var admin = Guid.NewGuid(); var owner = Guid.NewGuid(); var other = Guid.NewGuid();
        var sessions = new Dictionary<Guid, Guid>();
        foreach (var id in new[] { admin, owner, other })
        {
            sessions[id] = Guid.NewGuid();
            await Sql($"insert into auth.users(id,email,raw_user_meta_data) values('{id}','{id}@example.invalid','{{\"full_name\":\"Lifecycle fixture\"}}'); insert into auth.sessions(id,user_id) values('{sessions[id]}','{id}')");
        }
        await Sql($"update public.profiles set role='administrador' where id='{admin}'");
        async Task As(Guid id) => await Sql("reset role; set local role authenticated; select set_config('request.jwt.claims','" + JsonSerializer.Serialize(new { sub = id, session_id = sessions[id], role = "authenticated" }) + "',true)");
        await As(owner);
        await Sql($"update public.profiles set experiences='[\"Experience\"]',education='[\"Education\"]',competencies='[\"Skill\"]',certifications='[\"Certificate\"]',projects='[\"Project\"]' where id='{owner}'");
        var profileBefore = await Scalar<string>($"select jsonb_build_array(experiences,education,competencies,certifications,projects)::text from public.profiles where id='{owner}'");
        await Sql($"insert into public.access_requests(user_id,permission,justification) values('{owner}','publicar_vaga','Lifecycle fixture')");
        await As(admin);
        await Sql($"update public.access_requests set status='aprovada' where user_id='{owner}'");
        await As(owner);
        var company = await Scalar<Guid>($"insert into public.companies(owner_id,legal_name,trade_name) values('{owner}','Fixture','Fixture') returning id");
        var job = await Scalar<Guid>($"insert into public.jobs(company_id,author_id,title,description,category,employment_type,work_model,status) values('{company}','{owner}','Fixture job','Fixture job description','TI','CLT','remoto','published') returning id");
        await As(other);
        await Sql($"insert into public.applications(job_id,candidate_id) values('{job}','{other}')");
        await As(admin);
        await Denied($"select public.admin_begin_account_deletion('{owner}')", "23503", "third-party application blocks employer deletion before any cleanup");
        Check(await Scalar<string>($"select account_status from public.profiles where id='{owner}'") == "active", "blocked deletion leaves account state unchanged");
        await Sql("reset role");
        await Sql($"delete from public.applications where job_id='{job}' and candidate_id='{other}'");
        await As(owner);
        await Denied($"select public.admin_set_account_state('{other}',true)", "42501", "ordinary user cannot reactivate another account");
        await Denied($"select public.admin_begin_account_deletion('{other}')", "42501", "ordinary user cannot initiate deletion");
        await As(admin);
        await Denied($"select public.admin_set_account_state('{admin}',false)", "42501", "administrator cannot deactivate self");
        await Denied($"select public.admin_begin_account_deletion('{admin}')", "42501", "administrator cannot delete protected account");
        Check(await Scalar<int>($"select public.admin_set_account_state('{owner}',false)") == 1, "active account deactivated");
        await As(owner);
        Check(!await Scalar<bool>("select private.is_active_user()"), "deactivation blocks existing identity context");
        await As(admin);
        Check(await Scalar<int>($"select public.admin_set_account_state('{owner}',true)") == 1, "deactivated account reactivated");
        await As(owner);
        Check(await Scalar<bool>("select private.is_active_user()"), "reactivated identity regains access");
        Check(await Scalar<string>($"select jsonb_build_array(experiences,education,competencies,certifications,projects)::text from public.profiles where id='{owner}'") == profileBefore, "all five professional JSONB fields preserved");
        Check(await Scalar<bool>("select private.can_publish('publicar_vaga')"), "prior publishing permission preserved");
        Check(await Scalar<bool>($"select status='paused' and deleted_at is not null from public.jobs where id='{job}'"), "reactivation does not republish withdrawn ads");
        await Sql("reset role");
        // Fixture setup uses the administrator identity so trigger authorization stays representative.
        await As(admin);
        await Sql($"insert into public.access_requests(user_id,permission,justification) values('{admin}','publicar_vaga','Fixture')");
        var adminCompany = await Scalar<Guid>($"insert into public.companies(owner_id,legal_name,trade_name) values('{admin}','Admin fixture','Admin fixture') returning id");
        var foreignJob = await Scalar<Guid>($"insert into public.jobs(company_id,author_id,title,description,category,employment_type,work_model,status) values('{adminCompany}','{admin}','Foreign job','Foreign job description','TI','CLT','remoto','published') returning id");
        await As(owner);
        await Sql($"insert into public.applications(job_id,candidate_id) values('{foreignJob}','{owner}'); insert into public.resumes(user_id,content) values('{owner}',decode('255044462d312e37','hex')); insert into public.saved_jobs(user_id,job_id) values('{owner}','{foreignJob}')");
        await Sql("reset role");
        await Sql($"insert into storage.objects(bucket_id,name,owner_id) values('resumes','{owner}/cv.pdf','{owner}'); insert into storage.objects(bucket_id,name,owner) values('resumes','{owner}/legacy.pdf','{owner}'); insert into storage.objects(bucket_id,name,owner_id) values('resumes','{other}/cv.pdf','{other}')");
        await As(admin);
        var task = JsonDocument.Parse(await Scalar<string>($"select public.admin_begin_account_deletion('{owner}')::text"));
        var lease = task.RootElement.GetProperty("lease").GetGuid();
        Check(!task.RootElement.GetProperty("complete").GetBoolean(), "permanent deletion starts with durable lease");
        await Denied($"select public.admin_begin_account_deletion('{owner}')", "55P03", "duplicate concurrent deletion rejected");
        await Denied($"select public.admin_set_account_state('{owner}',true)", "55000", "partial deletion cannot reactivate account");
        await Denied($"update public.profiles set account_status='active',deleted_at=null where id='{owner}'", "55000", "direct profile API cannot bypass pending deletion");
        await Denied($"select public.account_deletion_files('{owner}','{lease}')", "42501", "administrator JWT cannot impersonate private service credential");
        await As(owner);
        Check(!await Scalar<bool>("select private.is_active_user()"), "pending deletion blocks existing session context");
        await Sql("reset role; set local role service_role");
        var files = JsonDocument.Parse(await Scalar<string>($"select public.account_deletion_files('{owner}','{lease}')::text"));
        Check(files.RootElement.GetArrayLength() == 2 && files.RootElement.EnumerateArray().All(file => file.GetProperty("name").GetString()!.StartsWith(owner.ToString())), "storage manifest includes modern and legacy owners, excludes third party");
        await Sql("reset role");
        await Denied($"delete from auth.users where id='{owner}'", "55000", "Auth deletion rolls back while storage remains");
        Check(await Scalar<long>($"select count(*) from auth.users where id='{owner}'") == 1, "storage failure preserves Auth account");
        // Local Storage API stand-in; production code never deletes storage metadata using SQL.
        await Sql($"delete from storage.objects where owner_id='{owner}' or owner='{owner}'");
        await Sql("create table private.lifecycle_extra_reference(user_id uuid references public.profiles(id))");
        await Sql($"insert into private.lifecycle_extra_reference values('{owner}')");
        await Denied($"delete from auth.users where id='{owner}'", "23503", "unexpected FK blocks whole Auth/relational transaction");
        Check(await Scalar<long>($"select count(*) from public.applications where candidate_id='{owner}'") == 1 && await Scalar<long>($"select count(*) from public.jobs where author_id='{owner}'") == 1, "failed Auth deletion rolls back purged related rows");
        await Sql("delete from private.lifecycle_extra_reference");
        await Sql($"delete from auth.users where id='{owner}'");
        Check(await Scalar<long>($"select count(*) from auth.users where id='{owner}'") == 0 && await Scalar<long>($"select count(*) from auth.sessions where user_id='{owner}'") == 0, "test Auth identity and sessions permanently removed");
        Check(await Scalar<long>($"select count(*) from public.profiles where id='{owner}'") == 0 && await Scalar<long>($"select count(*) from public.resumes where user_id='{owner}'") == 0, "profile and private PDF removed");
        Check(await Scalar<long>($"select count(*) from public.applications where candidate_id='{owner}'") == 0 && await Scalar<long>($"select count(*) from public.jobs where author_id='{owner}'") == 0 && await Scalar<long>($"select count(*) from public.companies where owner_id='{owner}'") == 0, "own applications, jobs and companies removed");
        Check(await Scalar<long>($"select count(*) from public.jobs where id='{foreignJob}'") == 1 && await Scalar<long>($"select count(*) from storage.objects where owner_id='{other}'") == 1, "third-party job and file preserved");
        await As(owner);
        Check(!await Scalar<bool>("select private.is_active_user()"), "old session context cannot access deleted identity");
        await As(admin);
        Check(JsonDocument.Parse(await Scalar<string>($"select public.admin_begin_account_deletion('{owner}')::text")).RootElement.GetProperty("complete").GetBoolean(), "retry after lost success response is idempotent");
        // Other user has applied to an administrator-owned job: deleting that employer is protected.
        await Denied($"select public.admin_begin_account_deletion('{admin}')", "42501", "administrator protection still holds after cleanup");
        await transaction.RollbackAsync();
        Console.WriteLine($"SUCCESS: {checks} account lifecycle PostgreSQL checks; isolated fixture transaction rolled back.");
    }
}
