using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Task2.Contracts;

namespace Task2.Modules;

/// <summary>
/// Модуль с Trie-роутером (оптимизированный поиск)
/// </summary>
public class TrieRouterModule : IModule
{
    public string Name => "TrieRouter";
    public IReadOnlyList<string> Dependencies => new List<string>();
    
    public void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<IRouter, TrieRouter>();
    }
    
    public async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var logger = serviceProvider.GetRequiredService<ILogger<TrieRouterModule>>();
        var router = serviceProvider.GetRequiredService<IRouter>();
        
        // Регистрируем базовые маршруты
        router.RegisterRoute("/", async _ => "Добро пожаловать! (Trie Router)");
        router.RegisterRoute("/hello/{name}", async p => 
            $"Hello, {p.GetValueOrDefault("name")}! (Trie Router)");
        router.RegisterRoute("/status", async _ => "Service is running (Trie Router)");
        router.RegisterRoute("/api/users/{id}", async p =>
            $"User {p.GetValueOrDefault("id")} data (Trie Router)");
        router.RegisterRoute("/api/posts/{postId}/comments/{commentId}", async p =>
            $"Post {p.GetValueOrDefault("postId")}, Comment {p.GetValueOrDefault("commentId")} (Trie Router)");
        
        logger.LogInformation("Модуль TrieRouter инициализирован с оптимизированными маршрутами");
        
        await Task.CompletedTask;
    }
}

public class TrieRouter : IRouter
{
    private readonly TrieNode _root = new();
    private readonly ILogger<TrieRouter> _logger;
    
    public TrieRouter(ILogger<TrieRouter> logger)
    {
        _logger = logger;
    }
    
    public void RegisterRoute(string path, Func<Dictionary<string, string>, Task<string>> handler)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = _root;
        
        foreach (var part in parts)
        {
            current = current.GetOrAddChild(part);
        }
        
        current.Handler = handler;
        _logger.LogDebug("Зарегистрирован маршрут в Trie: {Path}", path);
    }
    
    public async Task<string> RouteAsync(string path, Dictionary<string, string>? parameters = null)
    {
        parameters ??= new Dictionary<string, string>();
        
        // Специальная обработка для корневого пути
        if (path == "/")
        {
            if (_root.Handler != null)
            {
                return await _root.Handler(parameters);
            }
            return "404 - No handler for root path";
        }
        
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = _root;
        
        _logger.LogDebug("Поиск в Trie для пути: {Path}, частей: {Count}", path, parts.Length);
        
        for (int i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            _logger.LogDebug("Поиск части: {Part}", part);
            
            if (current.Children.TryGetValue(part, out var next))
            {
                current = next;
                _logger.LogDebug("Найдено точное совпадение: {Part}", part);
            }
            else
            {
                // Ищем параметризованный маршрут
                var paramNode = current.Children.FirstOrDefault(c => c.Key.StartsWith("{") && c.Key.EndsWith("}"));
                if (paramNode.Value != null)
                {
                    var paramName = paramNode.Key.Trim('{', '}');
                    parameters[paramName] = part;
                    current = paramNode.Value;
                    _logger.LogDebug("Найден параметр: {Name}={Value}", paramName, part);
                }
                else
                {
                    _logger.LogWarning("Маршрут не найден: {Path}", path);
                    return $"404 - Route not found: {path}";
                }
            }
        }
        
        if (current.Handler != null)
        {
            return await current.Handler(parameters);
        }
        
        return $"404 - No handler for: {path}";
    }
    
    private class TrieNode
    {
        public Dictionary<string, TrieNode> Children { get; } = new();
        public Func<Dictionary<string, string>, Task<string>>? Handler { get; set; }
        
        public TrieNode GetOrAddChild(string segment)
        {
            if (!Children.TryGetValue(segment, out var child))
            {
                child = new TrieNode();
                Children[segment] = child;
            }
            return child;
        }
    }
}