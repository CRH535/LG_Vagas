import { query, transaction } from '../config/database.js';

function page(queryParams) {
  const limit = Number(queryParams.limit ?? 20);
  const offset = (Number(queryParams.page ?? 1) - 1) * limit;
  return { limit, offset };
}

function setClause(data, allowed) {
  const entries = Object.entries(data).filter(([key, value]) => allowed.includes(key) && value !== undefined);
  return {
    sql: entries.map(([key], index) => `${key} = $${index + 1}`).join(', '),
    values: entries.map(([, value]) => value)
  };
}

export class PlatformRepository {
  constructor(dbQuery = query, tx = transaction) {
    this.query = dbQuery;
    this.tx = tx;
  }

  async health() {
    const { rows } = await this.query('select 1 as connected');
    return rows[0]?.connected === 1;
  }

  async profile(id) {
    const { rows } = await this.query(`select p.*, coalesce(r.rating_average, 0) rating_average, coalesce(r.review_count, 0) review_count from profiles p left join lateral (select round(avg(rating)::numeric, 2) rating_average, count(*) review_count from reviews where reviewed_user_id = p.id and status = 'published') r on true where p.id = $1 and p.deleted_at is null`, [id]);
    return rows[0];
  }

  async updateProfile(id, data) {
    const update = setClause(data, ['full_name', 'phone', 'city', 'state', 'bio', 'professional_title', 'profile_visibility', 'avatar_url', 'cover_url']);
    if (!update.sql) {
      return this.profile(id);
    }
    const { rows } = await this.query(`update profiles set ${update.sql}, updated_at = now() where id = $${update.values.length + 1} returning *`, [...update.values, id]);
    return rows[0];
  }

  async portfolio(profileId) {
    const { rows } = await this.query('select * from portfolio_items where user_id = $1 order by created_at desc', [profileId]);
    return rows;
  }

  async createPortfolio(userId, data) {
    const { rows } = await this.query('insert into portfolio_items (user_id, title, description, image_url, link_url) values ($1,$2,$3,$4,$5) returning *', [userId, data.title, data.description ?? null, data.image_url ?? null, data.link_url ?? null]);
    return rows[0];
  }

  async updatePortfolio(userId, itemId, data) {
    const update = setClause(data, ['title', 'description', 'image_url', 'link_url']);
    if (!update.sql) {
      const { rows } = await this.query('select * from portfolio_items where id=$1 and user_id=$2', [itemId, userId]);
      return rows[0];
    }
    const { rows } = await this.query(`update portfolio_items set ${update.sql}, updated_at=now() where id=$${update.values.length + 1} and user_id=$${update.values.length + 2} returning *`, [...update.values, itemId, userId]);
    return rows[0];
  }

  async deletePortfolio(userId, itemId) {
    const result = await this.query('delete from portfolio_items where id=$1 and user_id=$2', [itemId, userId]);
    return result.rowCount > 0;
  }

  async reviews(profileId, queryParams) {
    const { limit, offset } = page(queryParams);
    const { rows } = await this.query(`select r.*, p.full_name author_name, p.avatar_url author_avatar from reviews r join profiles p on p.id=r.author_id where r.reviewed_user_id=$1 and r.status='published' order by r.created_at desc limit $2 offset $3`, [profileId, limit, offset]);
    return rows;
  }

  async createAccessRequest(userId, data) {
    const { rows } = await this.query(`insert into access_requests (user_id, permission, justification) values ($1,$2,$3) on conflict (user_id, permission) where status in ('pendente','aprovada') do nothing returning *`, [userId, data.permission, data.justification]);
    return rows[0];
  }

  async myAccessRequests(userId) {
    const { rows } = await this.query('select * from access_requests where user_id=$1 order by requested_at desc', [userId]);
    return rows;
  }

  async createCompany(ownerId, data) {
    const { rows } = await this.query(`insert into companies (owner_id, legal_name, trade_name, cnpj, description, website, email, phone, city, state) values ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10) returning *`, [ownerId, data.legal_name, data.trade_name, data.cnpj ?? null, data.description ?? null, data.website ?? null, data.email ?? null, data.phone ?? null, data.city ?? null, data.state?.toUpperCase() ?? null]);
    return rows[0];
  }

  async company(id) {
    const { rows } = await this.query('select c.*, p.full_name owner_name from companies c join profiles p on p.id=c.owner_id where c.id=$1 and c.deleted_at is null', [id]);
    return rows[0];
  }

  async myCompanies(ownerId) {
    const { rows } = await this.query('select * from companies where owner_id=$1 and deleted_at is null order by created_at desc', [ownerId]);
    return rows;
  }

  async updateCompany(id, userId, isAdmin, data) {
    const update = setClause(data, ['legal_name', 'trade_name', 'cnpj', 'description', 'website', 'email', 'phone', 'city', 'state', 'logo_url']);
    if (!update.sql) {
      return this.company(id);
    }
    const ownerCheck = isAdmin ? '' : ` and owner_id = $${update.values.length + 2}`;
    const values = [...update.values, id, ...(isAdmin ? [] : [userId])];
    const { rows } = await this.query(`update companies set ${update.sql}, updated_at=now() where id=$${update.values.length + 1}${ownerCheck} and deleted_at is null returning *`, values);
    return rows[0];
  }

  async deleteCompany(id, userId, isAdmin) {
    const { rows } = await this.query(`update companies set deleted_at=now(), status='inactive', updated_at=now() where id=$1 and deleted_at is null ${isAdmin ? '' : 'and owner_id=$2'} returning id`, isAdmin ? [id] : [id, userId]);
    return rows[0];
  }

  async listJobs(filters) {
    const { limit, offset } = page(filters);
    const values = [];
    const clauses = [`j.deleted_at is null`];
    if (filters.status && filters.status !== 'all') {clauses.push(`j.status = $${values.push(filters.status)}`);}
    else if (filters.status !== 'all') {clauses.push(`j.status = 'published'`);}
    if (filters.q) {clauses.push(`(j.title || ' ' || j.description) ilike $${values.push(`%${filters.q}%`)}`);}
    if (filters.category) {clauses.push(`j.category = $${values.push(filters.category)}`);}
    if (filters.city) {clauses.push(`j.city ilike $${values.push(filters.city)}`);}
    if (filters.state) {clauses.push(`j.state = $${values.push(filters.state)}`);}
    if (filters.work_model) {clauses.push(`j.work_model = $${values.push(filters.work_model)}`);}
    if (filters.employment_type) {clauses.push(`j.employment_type = $${values.push(filters.employment_type)}`);}
    if (filters.company_id) {clauses.push(`j.company_id = $${values.push(filters.company_id)}`);}
    if (filters.salary_min) {clauses.push(`j.salary_max >= $${values.push(Number(filters.salary_min))}`);}
    const order = filters.sort === 'oldest' ? 'j.published_at asc nulls last' : filters.sort === 'salary_desc' ? 'j.salary_max desc nulls last' : 'j.published_at desc nulls last, j.created_at desc';
    values.push(limit, offset);
    const { rows } = await this.query(`select j.*, c.trade_name company_name, c.logo_url company_logo from jobs j join companies c on c.id=j.company_id where ${clauses.join(' and ')} order by ${order} limit $${values.length - 1} offset $${values.length}`, values);
    return rows;
  }

  async job(id, includePrivate = false) {
    const { rows } = await this.query(`select j.*, c.trade_name company_name, c.logo_url company_logo from jobs j join companies c on c.id=j.company_id where j.id=$1 and j.deleted_at is null ${includePrivate ? '' : "and j.status='published'"}`, [id]);
    return rows[0];
  }

  async manageableJob(id, userId, isAdmin) {
    return (await this.query(`select * from jobs where id=$1 and deleted_at is null ${isAdmin ? '' : 'and author_id=$2'}`, isAdmin ? [id] : [id, userId])).rows[0];
  }

  async createJob(authorId, data) {
    const { rows } = await this.query(`insert into jobs (company_id, author_id, title, description, category, employment_type, work_model, city, state, salary_min, salary_max, show_salary, experience_level, requirements, benefits, openings, application_deadline, status, published_at) select $1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12,$13,$14,$15,$16,$17,$18,case when $18='published' then now() end from companies where id=$1 and owner_id=$2 and deleted_at is null returning *`, [data.company_id, authorId, data.title, data.description, data.category, data.employment_type, data.work_model, data.city ?? null, data.state ?? null, data.salary_min ?? null, data.salary_max ?? null, data.show_salary, data.experience_level ?? null, data.requirements, data.benefits, data.openings, data.application_deadline ?? null, data.status]);
    return rows[0];
  }

  async updateJob(id, userId, isAdmin, data) {
    const update = setClause(data, ['title', 'description', 'category', 'employment_type', 'work_model', 'city', 'state', 'salary_min', 'salary_max', 'show_salary', 'experience_level', 'requirements', 'benefits', 'openings', 'application_deadline']);
    if (!update.sql) {return this.job(id, true);}
    const { rows } = await this.query(`update jobs set ${update.sql}, updated_at=now() where id=$${update.values.length + 1} and deleted_at is null ${isAdmin ? '' : `and author_id=$${update.values.length + 2}`} returning *`, [...update.values, id, ...(isAdmin ? [] : [userId])]);
    return rows[0];
  }

  async setJobStatus(id, userId, isAdmin, status) {
    const { rows } = await this.query(`update jobs set status=$1, published_at=case when $1='published' and published_at is null then now() else published_at end, closed_at=case when $1 in ('closed','cancelled') then now() else null end, updated_at=now() where id=$2 and deleted_at is null ${isAdmin ? '' : 'and author_id=$3'} returning *`, isAdmin ? [status, id] : [status, id, userId]);
    return rows[0];
  }

  async deleteJob(id, userId, isAdmin) {
    const { rows } = await this.query(`update jobs set deleted_at=now(), status='cancelled', updated_at=now() where id=$1 and deleted_at is null ${isAdmin ? '' : 'and author_id=$2'} returning id`, isAdmin ? [id] : [id, userId]);
    return rows[0];
  }

  async myJobs(userId) {
    const { rows } = await this.query('select j.*, c.trade_name company_name from jobs j join companies c on c.id=j.company_id where j.author_id=$1 and j.deleted_at is null order by j.created_at desc', [userId]);
    return rows;
  }

  async saveJob(userId, jobId) {
    const { rows } = await this.query(`insert into saved_jobs (user_id, job_id) select $1,$2 where exists (select 1 from jobs where id=$2 and status='published' and deleted_at is null) on conflict do nothing returning *`, [userId, jobId]);
    return rows[0];
  }

  async unsaveJob(userId, jobId) { return (await this.query('delete from saved_jobs where user_id=$1 and job_id=$2', [userId, jobId])).rowCount > 0; }
  async savedJobs(userId) { return (await this.query(`select j.*, c.trade_name company_name, s.created_at saved_at from saved_jobs s join jobs j on j.id=s.job_id join companies c on c.id=j.company_id where s.user_id=$1 and j.deleted_at is null order by s.created_at desc`, [userId])).rows; }

  async applyToJob(userId, jobId, data) {
    return this.tx(async (client) => {
      const job = (await client.query(`select * from jobs where id=$1 and status='published' and deleted_at is null and (application_deadline is null or application_deadline >= current_date) for update`, [jobId])).rows[0];
      if (!job) {return { reason: 'closed' };}
      if (job.author_id === userId) {return { reason: 'self' };}
      const inserted = await client.query(`insert into applications (job_id,candidate_id,resume_path,cover_message) values ($1,$2,$3,$4) on conflict (job_id,candidate_id) do nothing returning *`, [jobId, userId, data.resume_path, data.cover_message ?? null]);
      if (!inserted.rows[0]) {return { reason: 'duplicate' };}
      await client.query(`insert into application_status_history (application_id,new_status,changed_by,note) values ($1,'submitted',$2,'Candidatura enviada')`, [inserted.rows[0].id, userId]);
      await client.query(`insert into notifications (user_id,type,title,message,data) values ($1,'application_created','Nova candidatura','Uma nova candidatura foi recebida.',jsonb_build_object('application_id',$2,'job_id',$3))`, [job.author_id, inserted.rows[0].id, jobId]);
      return { application: inserted.rows[0] };
    });
  }

  async myApplications(userId, queryParams) {
    const { limit, offset } = page(queryParams);
    return (await this.query(`select a.*, j.title job_title, c.trade_name company_name from applications a join jobs j on j.id=a.job_id join companies c on c.id=j.company_id where a.candidate_id=$1 order by a.applied_at desc limit $2 offset $3`, [userId, limit, offset])).rows;
  }

  async application(id, userId, isAdmin) {
    const { rows } = await this.query(`select a.*, j.title job_title, j.author_id, c.trade_name company_name from applications a join jobs j on j.id=a.job_id join companies c on c.id=j.company_id where a.id=$1 and ($2 or a.candidate_id=$3 or j.author_id=$3)`, [id, isAdmin, userId]);
    return rows[0];
  }

  async jobApplications(jobId, userId, isAdmin) {
    const allowed = await this.query('select 1 from jobs where id=$1 and ($2 or author_id=$3)', [jobId, isAdmin, userId]);
    if (!allowed.rowCount) {return undefined;}
    const { rows } = await this.query(`select a.*, p.full_name candidate_name, p.professional_title from applications a join jobs j on j.id=a.job_id join profiles p on p.id=a.candidate_id where a.job_id=$1 and ($2 or j.author_id=$3) order by a.applied_at desc`, [jobId, isAdmin, userId]);
    return rows;
  }

  async cancelApplication(id, userId) {
    return this.tx(async (client) => {
      const current=(await client.query(`select * from applications where id=$1 and candidate_id=$2 and status not in ('approved','rejected','cancelled') for update`,[id,userId])).rows[0];
      if(!current){return undefined;}
      const updated=(await client.query(`update applications set status='cancelled',updated_at=now() where id=$1 returning *`,[id])).rows[0];
      await client.query(`insert into application_status_history (application_id,old_status,new_status,changed_by,note) values ($1,$2,'cancelled',$3,'Cancelada pelo candidato')`,[id,current.status,userId]);
      return updated;
    });
  }

  async setApplicationStatus(id, userId, isAdmin, status, note) {
    return this.tx(async (client) => {
      const current = (await client.query(`select a.*, j.author_id from applications a join jobs j on j.id=a.job_id where a.id=$1 and ($2 or j.author_id=$3) for update`, [id, isAdmin, userId])).rows[0];
      if (!current) {return undefined;}
      const updated = (await client.query('update applications set status=$1,updated_at=now() where id=$2 returning *', [status, id])).rows[0];
      await client.query('insert into application_status_history (application_id,old_status,new_status,changed_by,note) values ($1,$2,$3,$4,$5)', [id, current.status, status, userId, note ?? null]);
      await client.query(`insert into notifications (user_id,type,title,message,data) values ($1,'application_status','Candidatura atualizada','O status da sua candidatura foi atualizado.',jsonb_build_object('application_id',$2,'status',$3))`, [current.candidate_id, id, status]);
      return updated;
    });
  }

  async applicationHistory(id, userId, isAdmin) {
    const allowed = await this.application(id, userId, isAdmin);
    if (!allowed) {return undefined;}
    return (await this.query('select h.*,p.full_name changed_by_name from application_status_history h left join profiles p on p.id=h.changed_by where h.application_id=$1 order by h.created_at', [id])).rows;
  }

  async listServices(filters) {
    const { limit, offset } = page(filters); const values=[]; const clauses=[`s.deleted_at is null`];
    if(filters.status && filters.status !== 'all') {clauses.push(`s.status=$${values.push(filters.status)}`);} else if(filters.status !== 'all') {clauses.push(`s.status='published'`);}
    if(filters.q) {clauses.push(`(s.title || ' ' || s.description) ilike $${values.push(`%${filters.q}%`)}`);}
    if(filters.category) {clauses.push(`s.category=$${values.push(filters.category)}`);} if(filters.city) {clauses.push(`s.city ilike $${values.push(filters.city)}`);} if(filters.state) {clauses.push(`s.state=$${values.push(filters.state)}`);}
    if(filters.remote_available !== undefined) {clauses.push(`s.remote_available=$${values.push(String(filters.remote_available)==='true')}`);} if(filters.price_max) {clauses.push(`s.starting_price <= $${values.push(Number(filters.price_max))}`);}
    values.push(limit,offset); const {rows}=await this.query(`select s.*,p.full_name provider_name,p.avatar_url,coalesce(r.rating_average,0) rating_average,coalesce(r.review_count,0) review_count from services s join profiles p on p.id=s.provider_id left join lateral(select round(avg(rating)::numeric,2) rating_average,count(*) review_count from reviews where reviewed_user_id=s.provider_id and status='published') r on true where ${clauses.join(' and ')} order by s.created_at desc limit $${values.length-1} offset $${values.length}`,values); return rows;
  }

  async service(id, includePrivate=false) { return (await this.query(`select s.*,p.full_name provider_name,p.avatar_url from services s join profiles p on p.id=s.provider_id where s.id=$1 and s.deleted_at is null ${includePrivate?'':"and s.status='published'"}`,[id])).rows[0]; }
  async manageableService(id,userId,isAdmin){return (await this.query(`select * from services where id=$1 and deleted_at is null ${isAdmin?'':'and provider_id=$2'}`,isAdmin?[id]:[id,userId])).rows[0];}
  async createService(userId,d){return (await this.query(`insert into services(provider_id,title,category,description,starting_price,billing_type,city,state,remote_available,availability,status,published_at) values($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,case when $11='published' then now() end) returning *`,[userId,d.title,d.category,d.description,d.starting_price??null,d.billing_type,d.city??null,d.state??null,d.remote_available,d.availability??null,d.status])).rows[0];}
  async updateService(id,userId,isAdmin,data){const u=setClause(data,['title','category','description','starting_price','billing_type','city','state','remote_available','availability']);if(!u.sql){return this.service(id,true);}return (await this.query(`update services set ${u.sql},updated_at=now() where id=$${u.values.length+1} and deleted_at is null ${isAdmin?'':`and provider_id=$${u.values.length+2}`} returning *`,[...u.values,id,...(isAdmin?[]:[userId])])).rows[0];}
  async setServiceStatus(id,userId,isAdmin,status){return (await this.query(`update services set status=$1,published_at=case when $1='published' and published_at is null then now() else published_at end,updated_at=now() where id=$2 and deleted_at is null ${isAdmin?'':'and provider_id=$3'} returning *`,isAdmin?[status,id]:[status,id,userId])).rows[0];}
  async deleteService(id,userId,isAdmin){return (await this.query(`update services set deleted_at=now(),status='closed',updated_at=now() where id=$1 and deleted_at is null ${isAdmin?'':'and provider_id=$2'} returning id`,isAdmin?[id]:[id,userId])).rows[0];}
  async myServices(userId){return (await this.query('select * from services where provider_id=$1 and deleted_at is null order by created_at desc',[userId])).rows;}
  async addServiceMedia(serviceId,userId,data){return (await this.query(`insert into service_media(service_id,url,storage_path,media_type,display_order) select $1,$2,$3,$4,coalesce((select max(display_order)+1 from service_media where service_id=$1),0) where exists(select 1 from services where id=$1 and provider_id=$5 and deleted_at is null) returning *`,[serviceId,data.url,data.path,data.media_type,userId])).rows[0];}
  async deleteServiceMedia(serviceId,mediaId,userId){return (await this.query(`delete from service_media m using services s where m.id=$1 and m.service_id=$2 and s.id=m.service_id and s.provider_id=$3 returning m.*`,[mediaId,serviceId,userId])).rows[0];}

  async createServiceRequest(serviceId,clientId,data){return this.tx(async(c)=>{const s=(await c.query(`select * from services where id=$1 and status='published' and deleted_at is null`,[serviceId])).rows[0];if(!s){return {reason:'unavailable'};}if(s.provider_id===clientId){return {reason:'self'};}const r=(await c.query(`insert into service_requests(service_id,client_id,provider_id,need_description,proposed_budget,desired_date) values($1,$2,$3,$4,$5,$6) returning *`,[serviceId,clientId,s.provider_id,data.need_description,data.proposed_budget??null,data.desired_date??null])).rows[0];await c.query(`insert into notifications(user_id,type,title,message,data) values($1,'service_request_created','Nova solicitação de serviço','Você recebeu uma nova solicitação.',jsonb_build_object('request_id',$2))`,[s.provider_id,r.id]);return {request:r};});}
  async myServiceRequests(userId){return (await this.query(`select r.*,s.title service_title,pc.full_name client_name,pp.full_name provider_name from service_requests r join services s on s.id=r.service_id join profiles pc on pc.id=r.client_id join profiles pp on pp.id=r.provider_id where r.client_id=$1 or r.provider_id=$1 order by r.created_at desc`,[userId])).rows;}
  async serviceRequest(id,userId,isAdmin){return (await this.query(`select r.*,s.title service_title from service_requests r join services s on s.id=r.service_id where r.id=$1 and ($2 or r.client_id=$3 or r.provider_id=$3)`,[id,isAdmin,userId])).rows[0];}
  async setServiceRequestStatus(id,userId,isAdmin,status){return this.tx(async(c)=>{const r=(await c.query(`select * from service_requests where id=$1 and ($2 or client_id=$3 or provider_id=$3) for update`,[id,isAdmin,userId])).rows[0];if(!r){return undefined;}const u=(await c.query('update service_requests set status=$1,updated_at=now(),completed_at=case when $1=\'completed\' then now() else completed_at end where id=$2 returning *',[status,id])).rows[0];const recipient=userId===r.client_id?r.provider_id:r.client_id;await c.query(`insert into notifications(user_id,type,title,message,data) values($1,'service_request_status','Solicitação atualizada','O status da solicitação de serviço mudou.',jsonb_build_object('request_id',$2,'status',$3))`,[recipient,id,status]);return u;});}

  async createReview(requestId,userId,data){return this.tx(async(c)=>{const r=(await c.query(`select * from service_requests where id=$1 and client_id=$2 and status='completed'`,[requestId,userId])).rows[0];if(!r){return {reason:'not_completed'};}const review=(await c.query(`insert into reviews(author_id,reviewed_user_id,service_request_id,rating,comment) values($1,$2,$3,$4,$5) on conflict(service_request_id) do nothing returning *`,[userId,r.provider_id,requestId,data.rating,data.comment??null])).rows[0];if(!review){return {reason:'duplicate'};}await c.query(`insert into notifications(user_id,type,title,message,data) values($1,'review_received','Nova avaliação','Você recebeu uma nova avaliação.',jsonb_build_object('review_id',$2))`,[r.provider_id,review.id]);return {review};});}
  async updateReview(id,userId,data){const u=setClause(data,['rating','comment']);if(!u.sql){return (await this.query('select * from reviews where id=$1 and author_id=$2',[id,userId])).rows[0];}return (await this.query(`update reviews set ${u.sql},updated_at=now() where id=$${u.values.length+1} and author_id=$${u.values.length+2} returning *`,[...u.values,id,userId])).rows[0];}
  async deleteReview(id,userId,isAdmin){return (await this.query(`update reviews set status='removed',updated_at=now() where id=$1 ${isAdmin?'':'and author_id=$2'} returning id`,isAdmin?[id]:[id,userId])).rows[0];}

  async createConversation(userId,participantId,initialMessage){return this.tx(async(c)=>{const participant=(await c.query(`select 1 from profiles where id=$1 and account_status='active' and deleted_at is null`,[participantId])).rowCount;if(!participant){return {reason:'participant'};}const existing=(await c.query(`select cp1.conversation_id id from conversation_participants cp1 join conversation_participants cp2 on cp2.conversation_id=cp1.conversation_id where cp1.user_id=$1 and cp2.user_id=$2 and (select count(*) from conversation_participants x where x.conversation_id=cp1.conversation_id)=2 limit 1`,[userId,participantId])).rows[0];let id=existing?.id;if(!id){id=(await c.query('insert into conversations default values returning id')).rows[0].id;await c.query('insert into conversation_participants(conversation_id,user_id) values($1,$2),($1,$3)',[id,userId,participantId]);}if(initialMessage){await c.query('insert into messages(conversation_id,sender_id,content) values($1,$2,$3)',[id,userId,initialMessage]);await c.query(`insert into notifications(user_id,type,title,message,data) values($1,'message_received','Nova mensagem','Você recebeu uma nova mensagem.',jsonb_build_object('conversation_id',$2))`,[participantId,id]);}return {id};});}
  async conversations(userId){return (await this.query(`select c.id,c.updated_at,(select m.content from messages m where m.conversation_id=c.id order by m.sent_at desc limit 1) last_message,(select max(m.sent_at) from messages m where m.conversation_id=c.id) last_message_at,json_agg(json_build_object('id',p.id,'full_name',p.full_name,'avatar_url',p.avatar_url)) filter(where p.id<>$1) participants from conversations c join conversation_participants mine on mine.conversation_id=c.id and mine.user_id=$1 join conversation_participants cp on cp.conversation_id=c.id join profiles p on p.id=cp.user_id group by c.id order by last_message_at desc nulls last`,[userId])).rows;}
  async messages(conversationId,userId,queryParams){const {limit,offset}=page(queryParams);const member=await this.query('select 1 from conversation_participants where conversation_id=$1 and user_id=$2',[conversationId,userId]);if(!member.rowCount){return undefined;}const {rows}=await this.query(`select m.*,p.full_name sender_name,p.avatar_url sender_avatar from messages m join profiles p on p.id=m.sender_id where m.conversation_id=$1 order by m.sent_at desc limit $3 offset $4`,[conversationId,userId,limit,offset]);return rows.reverse();}
  async sendMessage(conversationId,userId,content){return this.tx(async(c)=>{const member=(await c.query('select 1 from conversation_participants where conversation_id=$1 and user_id=$2',[conversationId,userId])).rowCount;if(!member){return undefined;}const m=(await c.query('insert into messages(conversation_id,sender_id,content) values($1,$2,$3) returning *',[conversationId,userId,content])).rows[0];await c.query('update conversations set updated_at=now() where id=$1',[conversationId]);await c.query(`insert into notifications(user_id,type,title,message,data) select user_id,'message_received','Nova mensagem','Você recebeu uma nova mensagem.',jsonb_build_object('conversation_id',$1,'message_id',$2) from conversation_participants where conversation_id=$1 and user_id<>$3`,[conversationId,m.id,userId]);return m;});}
  async readConversation(conversationId,userId){const member=await this.query('select 1 from conversation_participants where conversation_id=$1 and user_id=$2',[conversationId,userId]);if(!member.rowCount){return undefined;}const r=await this.query(`update messages set read_at=coalesce(read_at,now()) where conversation_id=$1 and sender_id<>$2 returning id`,[conversationId,userId]);return r.rowCount;}

  async notifications(userId,queryParams){const {limit,offset}=page(queryParams);return (await this.query('select * from notifications where user_id=$1 order by created_at desc limit $2 offset $3',[userId,limit,offset])).rows;}
  async readNotification(id,userId){return (await this.query('update notifications set read_at=coalesce(read_at,now()) where id=$1 and user_id=$2 returning *',[id,userId])).rows[0];}
  async readAllNotifications(userId){return (await this.query('update notifications set read_at=coalesce(read_at,now()) where user_id=$1 and read_at is null',[userId])).rowCount;}
  async unreadCount(userId){return Number((await this.query('select count(*) count from notifications where user_id=$1 and read_at is null',[userId])).rows[0].count);}

  async preferences(userId){return (await this.query('select * from user_preferences where user_id=$1',[userId])).rows[0];}
  async updatePreferences(userId,data){const u=setClause(data,['notification_settings','privacy_settings','interest_categories','preferred_work_models','preferred_city','salary_min','salary_max','service_availability']);if(!u.sql){return this.preferences(userId);}await this.query('insert into user_preferences(user_id) values($1) on conflict do nothing',[userId]);return (await this.query(`update user_preferences set ${u.sql},updated_at=now() where user_id=$${u.values.length+1} returning *`,[...u.values,userId])).rows[0];}

  async adminDashboard(){const {rows}=await this.query(`select (select count(*) from profiles) total_users,(select count(*) from profiles where account_status='active') active_users,(select count(*) from profiles where account_status='blocked') blocked_users,(select count(*) from access_requests where status='pendente') pending_requests,(select count(*) from jobs where status='published' and deleted_at is null) published_jobs,(select count(*) from services where status='published' and deleted_at is null) published_services,(select count(*) from applications) applications,(select count(*) from service_requests) service_requests,(select coalesce(json_agg(x),'[]') from (select id,full_name,created_at from profiles order by created_at desc limit 10)x) recent_signups`);return rows[0];}
  async adminUsers(filters){const {limit,offset}=page(filters);return (await this.query(`select id,full_name,phone,city,state,role,account_status,created_at from profiles where ($1::text is null or full_name ilike '%'||$1||'%') order by created_at desc limit $2 offset $3`,[filters.q??null,limit,offset])).rows;}
  async setUserStatus(id,adminId,status){return this.tx(async(c)=>{const u=(await c.query('update profiles set account_status=$1,updated_at=now() where id=$2 returning *',[status,id])).rows[0];if(u){await c.query(`insert into audit_logs(admin_id,action,target_type,target_id,details) values($1,$2,'profile',$3,jsonb_build_object('status',$4))`,[adminId,status==='blocked'?'user_blocked':'user_unblocked',id,status]);}return u;});}
  async adminAccessRequests(filters){const {limit,offset}=page(filters);return (await this.query(`select a.*,p.full_name,p.phone from access_requests a join profiles p on p.id=a.user_id where ($1::text is null or a.status=$1) order by a.requested_at desc limit $2 offset $3`,[filters.status??null,limit,offset])).rows;}
  async accessRequest(id){return (await this.query('select * from access_requests where id=$1',[id])).rows[0];}
  async decideAccessRequest(id,adminId,status,reason){return this.tx(async(c)=>{const r=(await c.query(`update access_requests set status=$1,reviewed_by=$2,decision_reason=$3,decided_at=now(),updated_at=now() where id=$4 returning *`,[status,adminId,reason??null,id])).rows[0];if(r){await c.query(`insert into audit_logs(admin_id,action,target_type,target_id,details) values($1,$2,'access_request',$3,jsonb_build_object('permission',$4,'reason',$5))`,[adminId,`access_${status}`,id,r.permission,reason??null]);await c.query(`insert into notifications(user_id,type,title,message,data) values($1,'access_request_decision','Solicitação de permissão atualizada',$2,jsonb_build_object('request_id',$3,'status',$4))`,[r.user_id,`Sua solicitação foi ${status}.`,id,status]);}return r;});}
  async auditLogs(filters){const {limit,offset}=page(filters);return (await this.query(`select a.*,p.full_name admin_name from audit_logs a join profiles p on p.id=a.admin_id order by a.created_at desc limit $1 offset $2`,[limit,offset])).rows;}

  async globalSearch(filters){const {limit,offset}=page(filters);const q=`%${filters.q??''}%`;const type=filters.type;const result={};if(type==='all'||type==='jobs'){result.jobs=(await this.query(`select id,title,category,city,state,'job' type from jobs where status='published' and deleted_at is null and (title || ' ' || description) ilike $1 and ($2::text is null or city ilike $2) and ($3::text is null or state=$3) limit $4 offset $5`,[q,filters.city??null,filters.state??null,limit,offset])).rows;}if(type==='all'||type==='services'){result.services=(await this.query(`select id,title,category,city,state,'service' type from services where status='published' and deleted_at is null and (title || ' ' || description) ilike $1 and ($2::text is null or city ilike $2) and ($3::text is null or state=$3) limit $4 offset $5`,[q,filters.city??null,filters.state??null,limit,offset])).rows;}if(type==='all'||type==='professionals'){result.professionals=(await this.query(`select id,full_name,professional_title,city,state,avatar_url,'professional' type from profiles where account_status='active' and deleted_at is null and profile_visibility='public' and (full_name || ' ' || coalesce(professional_title,'')) ilike $1 and ($2::text is null or city ilike $2) and ($3::text is null or state=$3) limit $4 offset $5`,[q,filters.city??null,filters.state??null,limit,offset])).rows;}if(type==='all'||type==='companies'){result.companies=(await this.query(`select id,trade_name,description,city,state,logo_url,'company' type from companies where status='active' and deleted_at is null and (trade_name || ' ' || coalesce(description,'')) ilike $1 and ($2::text is null or city ilike $2) and ($3::text is null or state=$3) limit $4 offset $5`,[q,filters.city??null,filters.state??null,limit,offset])).rows;}return result;}
}
