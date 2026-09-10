using Legasys.PrintBridge.Config;
using Legasys.PrintBridge.Forms;
using Legasys.PrintBridge.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Legasys.PrintBridge;

internal static class Program
{
    [STAThread]
    private static async Task Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.AddProvider(new DailyFileLoggerProvider());
        var defaults = builder.Configuration
            .GetSection(PrintAgentOptions.SectionName)
            .Get<PrintAgentOptions>() ?? new PrintAgentOptions();
        var settingsStore = new UserSettingsStore();
        var credentials = new CredentialStore();
        var options = settingsStore.Load(defaults);
        var alreadyEnrolled = !string.IsNullOrWhiteSpace(credentials.LoadToken());
        var requiresProductionMigration = PrintAgentOptions.UsesLegacyExampleUrl(options.BaseUrl)
            || (alreadyEnrolled && !settingsStore.Exists);

        if (requiresProductionMigration)
        {
            options.BaseUrl = PrintAgentOptions.ProductionBaseUrl;
        }

        if (!alreadyEnrolled
            || requiresProductionMigration
            || !AgentSetupForm.HasValidServerUrl(options.BaseUrl))
        {
            using var setup = new AgentSetupForm(
                options,
                alreadyEnrolled && !requiresProductionMigration);
            if (setup.ShowDialog() != DialogResult.OK) return;
            options = setup.Result;
            settingsStore.Save(options);
            if (setup.ShouldResetCredential) credentials.DeleteToken();
        }

        builder.Services.AddSingleton(Options.Create(options));
        builder.Services.AddSingleton(settingsStore);
        builder.Services.AddSingleton(credentials);
        builder.Services.AddHttpClient<PrintAgentApiClient>();
        builder.Services.AddSingleton<JobLedger>();
        builder.Services.AddSingleton<PdfPrintService>();
        builder.Services.AddSingleton<AgentStatus>();
        builder.Services.AddSingleton<TrayApplicationContext>();
        builder.Services.AddHostedService<PrintWorker>();

        using var host = builder.Build();
        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Legasys.PrintBridge");
        logger.LogInformation(
            "Agente iniciando. Versión {Version}; equipo {MachineName}; servidor {BaseUrl}; impresora {PrinterName}",
            PrintAgentApiClient.Version,
            Environment.MachineName,
            options.BaseUrl,
            string.IsNullOrWhiteSpace(options.PrinterName) ? "Predeterminada de Windows" : options.PrinterName);
        await host.StartAsync();
        Application.Run(host.Services.GetRequiredService<TrayApplicationContext>());
        await host.StopAsync(TimeSpan.FromSeconds(10));
        logger.LogInformation("Agente detenido normalmente");
    }
}
