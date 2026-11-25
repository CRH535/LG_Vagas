(() => {
    const editar = document.querySelector('[data-perfil-editar]');
    const editor = document.getElementById('perfil-edicao');
    editar.addEventListener('click', () => {
        editor.open = true;
        editor.querySelector('summary').focus({ preventScroll: true });
    });

    const compartilhar = document.querySelector('[data-perfil-compartilhar]');
    const opcoes = document.querySelector('[data-perfil-compartilhar-opcoes]');
    const endereco = document.getElementById('perfil-endereco');
    const status = document.querySelector('[data-perfil-copia-status]');
    compartilhar.addEventListener('click', async () => {
        const link = document.querySelector('[data-meu-portfolio]');
        if (!link?.href) return;
        try {
            await navigator.clipboard.writeText(link.href);
            opcoes.hidden = true;
            status.textContent = 'Link do portfólio copiado.';
            status.hidden = false;
        } catch {
            status.hidden = true;
            endereco.value = link.href;
            opcoes.hidden = false;
            endereco.select();
        }
    });
})();
