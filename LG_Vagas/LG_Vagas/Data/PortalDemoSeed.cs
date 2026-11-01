using LG_Vagas.Models.Portal;
using Microsoft.EntityFrameworkCore;
namespace LG_Vagas.Data;
public static class PortalDemoSeed
{
    // Apenas em Development, na criação do banco de demonstração.
    public static async Task SeedAsync(PortalDbContext db)
    {
        if (!await db.Vagas.AnyAsync())
        {
            db.Vagas.AddRange(
                new Vaga { Titulo="Atendente de loja (exemplo)", Empresa="Empresa Demonstrativa", Cidade="Cidade Exemplo", Modalidade="Presencial", TipoContrato="CLT", FaixaSalarial="A combinar", Descricao="Oportunidade ilustrativa de atendimento ao público, organização da loja e suporte aos clientes. Este anúncio não é real.", Requisitos="Boa comunicação e organização.", Demonstracao=true },
                new Vaga { Titulo="Desenvolvedor(a) Front-end (exemplo)", Empresa="Estúdio Exemplo", Cidade="Cidade Exemplo", Modalidade="Remoto", TipoContrato="PJ", FaixaSalarial="A combinar", Descricao="Vaga fictícia para exemplificar a apresentação de oportunidades e a navegação pelo LG Vagas.", Requisitos="Conhecimentos básicos de HTML, CSS e JavaScript.", Demonstracao=true },
                new Vaga { Titulo="Assistente administrativo (exemplo)", Empresa="Escritório Demonstrativo", Cidade="Cidade Exemplo", Modalidade="Híbrido", TipoContrato="CLT", FaixaSalarial="A combinar", Descricao="Anúncio de demonstração para visualizar a lista e os detalhes de vagas na plataforma.", Requisitos="Organização e conhecimentos de informática.", Demonstracao=true }
            );
        }
        if (!await db.Servicos.AnyAsync())
        {
            db.Servicos.AddRange(
                new Servico { Titulo="Serviços elétricos residenciais (exemplo)", Categoria="Elétrica", Cidade="Cidade Exemplo", Profissional="Profissional Demonstrativo", PrecoIndicativo="Sob orçamento", Descricao="Serviço fictício apresentado apenas para testar o fluxo de navegação e a exibição do perfil profissional.", Demonstracao=true },
                new Servico { Titulo="Aulas de reforço escolar (exemplo)", Categoria="Educação", Cidade="Cidade Exemplo", Profissional="Profissional Demonstrativo", PrecoIndicativo="Sob consulta", Descricao="Anúncio demonstrativo de aulas particulares, sem oferta comercial real.", Demonstracao=true },
                new Servico { Titulo="Manutenção de computadores (exemplo)", Categoria="Tecnologia", Cidade="Cidade Exemplo", Profissional="Profissional Demonstrativo", PrecoIndicativo="Sob orçamento", Descricao="Serviço demonstrativo para testes de pesquisa e detalhes da plataforma LG Vagas.", Demonstracao=true }
            );
        }
        await db.SaveChangesAsync();
    }
}
