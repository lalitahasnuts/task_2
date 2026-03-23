using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Task2.Contracts;

namespace Task2.Modules;

/// <summary>
/// Модуль с линейным роутером (простой поиск)
/// </summary>
public class LinearRouterModule : IModule
{
    public string Name => "LinearRouter";
    public IReadOnlyList<string> Dependencies => new List<string>();
    
    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<IRouter, LinearRouter>();
    }
    
    public async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var logger = serviceProvider.GetRequiredService<ILogger<LinearRouterModule>>();
        var router = serviceProvider.GetRequiredService<IRouter>();
        
        // Регистрируем базовые маршруты
        router.RegisterRoute("/", async _ => "Добро пожаловать! (Linear Router)");
        router.RegisterRoute("/hello/{name}", async p => 
            $"Hello, {p.GetValueOrDefault("name")}! (Linear Router)");
        router.RegisterRoute("/status", async _ => "Service is running (Linear Router)");
        
        logger.LogInformation("Модуль LinearRouter инициализирован с базовыми маршрутами");
        
        await Task.CompletedTask;
    }
}

public class LinearRouter : IRouter
{
    private readonly List<(string Pattern, Func<Dictionary<string, string>, Task<string>> Handler)> _routes = new();
    private readonly ILogger<LinearRouter> _logger;
    
    public LinearRouter(ILogger<LinearRouter> logger)
    {
        _logger = logger;
    }
    
    public void RegisterRoute(string path, Func<Dictionary<string, string>, Task<string>> handler)
    {
        _routes.Add((path, handler));
        _logger.LogDebug("Зарегистрирован маршрут: {Path}", path);
    }
    
    public async Task<string> RouteAsync(string path, Dictionary<string, string>? parameters = null)
    {
        parameters ??= new Dictionary<string, string>();
        
        _logger.LogDebug("=== Поиск маршрута для пути: '{Path}' ===", path);
        _logger.LogDebug("Всего зарегистрировано маршрутов: {Count}", _routes.Count);
        
        foreach (var (pattern, _) in _routes)
        {
            _logger.LogDebug("  Зарегистрированный маршрут: '{Pattern}'", pattern);
        }
        
        foreach (var (pattern, handler) in _routes)
        {
            _logger.LogDebug("Проверка: '{Pattern}' vs '{Path}'", pattern, path);
            
            if (MatchRoute(pattern, path, parameters))
            {
                _logger.LogDebug("✓ Найден маршрут: {Pattern} для {Path}", pattern, path);
                return await handler(parameters);
            }
            else
            {
                _logger.LogDebug("✗ Не совпадает: {Pattern} vs {Path}", pattern, path);
            }
        }
        
        _logger.LogWarning("Маршрут не найден: {Path}", path);
        return $"404 - Route not found: {path}";
    }
    
    private bool MatchRoute(string pattern, string path, Dictionary<string, string> parameters)
    {
        _logger.LogDebug("    MatchRoute: pattern='{Pattern}', path='{Path}'", pattern, path);
        
        // Разбиваем на части
        var patternParts = pattern.Split('/');
        var pathParts = path.Split('/');
        
        _logger.LogDebug("    patternParts: [{PatternParts}]", string.Join(", ", patternParts));
        _logger.LogDebug("    pathParts: [{PathParts}]", string.Join(", ", pathParts));
        
        // Проверяем корневой путь
        if (pattern == "/" && path == "/")
        {
            _logger.LogDebug("    Корневой путь совпадает");
            return true;
        }
        
        // Если длины не совпадают - не совпадает
        if (patternParts.Length != pathParts.Length)
        {
            _logger.LogDebug("    Длина не совпадает: {PatternLen} vs {PathLen}", patternParts.Length, pathParts.Length);
            return false;
        }
        
        // Сравниваем каждую часть
        for (int i = 0; i < patternParts.Length; i++)
        {
            _logger.LogDebug("    Сравнение части {I}: patternPart='{PatternPart}', pathPart='{PathPart}'", i, patternParts[i], pathParts[i]);
            
            // Если это параметр (в фигурных скобках)
            if (patternParts[i].StartsWith("{") && patternParts[i].EndsWith("}"))
            {
                var paramName = patternParts[i].Trim('{', '}');
                parameters[paramName] = pathParts[i];
                _logger.LogDebug("    Параметр {Name} = {Value}", paramName, pathParts[i]);
            }
            // Иначе должно быть точное совпадение
            else if (patternParts[i] != pathParts[i])
            {
                _logger.LogDebug("    Часть не совпадает: '{PatternPart}' vs '{PathPart}'", patternParts[i], pathParts[i]);
                return false;
            }
        }
        
        _logger.LogDebug("    Все части совпали!");
        return true;
    }
}