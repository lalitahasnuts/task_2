using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Task2.Contracts;

namespace Task2.Modules;

/// <summary>
/// Модуль для бенчмаркинга и измерения производительности
/// </summary>
public class BenchmarkModule : IModule
{
    public string Name => "Benchmark";
    public IReadOnlyList<string> Dependencies => new List<string> { "LinearRouter" };
    
    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<IBenchmarkService, BenchmarkService>();
    }
    
    public async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var logger = serviceProvider.GetRequiredService<ILogger<BenchmarkModule>>();
        var benchmarkService = serviceProvider.GetRequiredService<IBenchmarkService>();
        
        logger.LogInformation("Модуль Benchmark инициализирован");
        
        // Запускаем бенчмаркинг в фоне
        _ = Task.Run(async () =>
        {
            await Task.Delay(2000);
            await benchmarkService.RunBenchmarkAsync();
        });
        
        await Task.CompletedTask;
    }
}

public interface IBenchmarkService
{
    Task RunBenchmarkAsync();
}

public class BenchmarkService : IBenchmarkService
{
    private readonly ILogger<BenchmarkService> _logger;
    private readonly IRouter? _router;
    
    public BenchmarkService(ILogger<BenchmarkService> logger, IRouter? router = null)
    {
        _logger = logger;
        _router = router;
    }
    
    public async Task RunBenchmarkAsync()
    {
        _logger.LogInformation("Запуск бенчмаркинга...");
        
        var sw = Stopwatch.StartNew();
        
        if (_router != null)
        {
            for (int i = 0; i < 1000; i++)
            {
                await _router.RouteAsync($"/test/{i}");
            }
        }
        
        sw.Stop();
        _logger.LogInformation("Бенчмаркинг завершен за {Elapsed} мс", sw.ElapsedMilliseconds);
        
        await Task.CompletedTask;
    }
}