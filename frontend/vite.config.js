import { defineConfig } from 'vite';

export default defineConfig({
    envDir: false,
    publicDir: false,
    build: {
        outDir: '../LG_Vagas/LG_Vagas/wwwroot/frontend',
        emptyOutDir: false,
        lib: {
            entry: {
                vagas: 'src/vagas.js', portal: 'src/portal.js', conta: 'src/conta.js',
                gestao: 'src/gestao.js', admin: 'src/admin.js', sair: 'src/sair.js',
            },
            formats: ['es'],
            fileName: (_, nome) => nome + '.js',
        },
    },
});
