const modelos = document.createElement('template');
modelos.innerHTML = `
    <template data-vaga>
        <article class="lv-list-card">
            <div class="lv-brand-icon"></div>
            <div class="lv-list-body">
                <div class="lv-list-top"><h3><a></a></h3><span class="lv-demo-tag">Exemplo</span></div>
                <p class="lv-quiet mb-2"></p>
                <div class="lv-tags"></div>
            </div>
            <a class="btn btn-sm btn-primary lv-card-action">Ver vaga</a>
        </article>
    </template>
    <template data-servico>
        <article class="lv-service-card">
            <div class="lv-service-icon"></div>
            <div>
                <div class="lv-service-type"><span data-categoria></span> <span class="lv-demo-tag ms-1">Exemplo</span></div>
                <h3><a></a></h3><p class="lv-quiet"></p>
            </div>
            <div class="mt-auto d-flex justify-content-between align-items-center gap-2">
                <small></small><a class="btn btn-sm btn-outline-primary">Ver detalhes</a>
            </div>
        </article>
    </template>`;

export function preencherEtiquetas(container, valores) {
    for (const valor of valores) {
        if (!valor?.trim()) continue;
        const etiqueta = document.createElement('span');
        etiqueta.textContent = valor;
        container.append(etiqueta);
    }
}

export function precoServico(servico) {
    return servico.precoIndicativo?.trim() ? servico.precoIndicativo : 'Preço sob consulta';
}

export function cartaoVaga(vaga, prefixo) {
    const cartao = modelos.content.querySelector('[data-vaga]').content.cloneNode(true);
    const url = prefixo + encodeURIComponent(vaga.id);
    const titulo = cartao.querySelector('h3 a');
    titulo.textContent = vaga.titulo;
    titulo.href = url;
    cartao.querySelector('.lv-card-action').href = url;
    cartao.querySelector('.lv-brand-icon').textContent = vaga.empresa.charAt(0).toUpperCase();
    if (!vaga.demonstracao) cartao.querySelector('.lv-demo-tag').remove();
    cartao.querySelector('p').textContent = `${vaga.empresa} · ${vaga.cidade ?? ''}`;
    preencherEtiquetas(cartao.querySelector('.lv-tags'), [vaga.modalidade, vaga.tipoContrato, vaga.faixaSalarial]);
    return cartao;
}

export function cartaoServico(servico, prefixo) {
    const cartao = modelos.content.querySelector('[data-servico]').content.cloneNode(true);
    const url = prefixo + encodeURIComponent(servico.id);
    const titulo = cartao.querySelector('h3 a');
    titulo.textContent = servico.titulo;
    titulo.href = url;
    cartao.querySelector('.btn').href = url;
    cartao.querySelector('.lv-service-icon').textContent = servico.categoria.charAt(0).toUpperCase();
    cartao.querySelector('[data-categoria]').textContent = servico.categoria;
    if (!servico.demonstracao) cartao.querySelector('.lv-demo-tag').remove();
    cartao.querySelector('p').textContent = `${servico.profissional} · ${servico.cidade ?? ''}`;
    cartao.querySelector('small').textContent = precoServico(servico);
    return cartao;
}
