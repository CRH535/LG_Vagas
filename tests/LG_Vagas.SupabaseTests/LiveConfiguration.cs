using LG_Vagas.Configuration;
using Microsoft.Extensions.Configuration;

public static class LiveConfiguration
{
    public static ConfigurationManager Load()
    {
        var configuration = new ConfigurationManager();
        var contentRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../LG_Vagas/LG_Vagas"));
        configuration.AddLocalDotEnv(contentRoot);
        return configuration;
    }
}
