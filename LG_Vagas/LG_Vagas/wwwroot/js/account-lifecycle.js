(() => {
    const modal = document.getElementById('delete-account-modal');
    const form = document.getElementById('delete-account-form');
    const input = document.getElementById('delete-account-confirmation');
    const submit = document.getElementById('delete-account-submit');
    const error = document.getElementById('delete-account-error');
    const baseApi = modal.closest('[data-admin-base]')?.dataset.adminBase;
    let busy = false;
    const validate = () => { submit.disabled = busy || input.value !== 'EXCLUIR'; };
    input.addEventListener('input', validate);
    modal.addEventListener('show.bs.modal', event => {
        const button = event.relatedTarget;
        document.getElementById('delete-account-name').textContent = button.dataset.accountName;
        document.getElementById('delete-account-id').textContent = button.dataset.accountId;
        form.action = button.dataset.accountAction;
        form.dataset.accountId = button.dataset.accountId;
        input.value = '';
        error.hidden = true;
        validate();
    });
    modal.addEventListener('shown.bs.modal', () => input.focus());
    modal.addEventListener('hide.bs.modal', event => {
        if (busy) event.preventDefault();
        else if (modal.contains(document.activeElement)) document.activeElement.blur();
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (busy || input.value !== 'EXCLUIR') return;
        busy = true;
        form.setAttribute('aria-busy', 'true');
        const body = new FormData(form);
        modal.querySelectorAll('button, input').forEach(control => { control.disabled = true; });
        submit.textContent = 'Excluindo…';
        error.hidden = true;
        try {
            const headers = { Accept: 'application/json' };
            let endpoint = form.action;
            let payload = body;
            if (baseApi) {
                endpoint = baseApi + 'api/v1/admin/usuarios/' + encodeURIComponent(form.dataset.accountId) + '/exclusao';
                headers['Content-Type'] = 'application/json';
                headers.RequestVerificationToken = body.get('__RequestVerificationToken');
                payload = JSON.stringify({ confirmacao: input.value });
            }
            const response = await fetch(endpoint, { method: 'POST', body: payload, headers });
            if (!response.ok) {
                const contentType = response.headers.get('content-type') || '';
                const message = contentType.includes('json') ? await response.json() : await response.text();
                throw new Error((typeof message === 'string' ? message : message?.detail) || 'Não foi possível concluir a exclusão.');
            }
            const result = await response.json();
            if (result.deleted !== true) throw new Error('A exclusão não foi confirmada pelo servidor.');
            if (baseApi) {
                try { sessionStorage.setItem('lgvagas-gestao-aviso', 'Conta e dados associados excluídos permanentemente.'); }
                catch { /* O redirecionamento continua sem armazenamento local. */ }
            }
            window.location.assign(form.dataset.listUrl);
        } catch (failure) {
            error.textContent = failure instanceof SyntaxError || failure instanceof TypeError || !(failure instanceof Error)
                ? 'Não foi possível confirmar a exclusão. Atualize a lista antes de tentar novamente.' : failure.message;
            error.hidden = false;
            busy = false;
            form.removeAttribute('aria-busy');
            modal.querySelectorAll('button, input').forEach(control => { control.disabled = false; });
            submit.textContent = 'Excluir permanentemente';
            validate();
        }
    });
    if (baseApi) return;
    document.querySelectorAll('form[data-account-state]').forEach(stateForm => stateForm.addEventListener('submit', event => {
        if (event.defaultPrevented) return;
        stateForm.querySelectorAll('button').forEach(button => { button.disabled = true; button.textContent = 'Aguarde…'; });
    }));
})();
