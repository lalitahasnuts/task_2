using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Task2.Contracts;

namespace Task2.Core;

/// <summary>
/// Загрузчик приложения, отвечающий за обнаружение модулей,
/// проверку зависимостей и запуск в правильном порядке
/// </summary>
public class ApplicationBootstrapper
{
    private readonly ILogger _logger;
    private readonly IServiceCollection _services;
    private readonly List<IModule> _modules = new();
    
    public ApplicationBootstrapper(IServiceCollection services, ILogger logger)
    {
        _services = services;
        _logger = logger;
    }
    
    /// <summary>
    /// Загрузить модули из указанной директории
    /// </summary>
    public async Task<IServiceProvider> LoadModulesAsync(string modulesPath, List<string> moduleNames)
    {
        _logger.LogInformation("Загрузка модулей из {Path}", modulesPath);
        
        if (!Directory.Exists(modulesPath))
        {
            _logger.LogWarning("Директория модулей не существует: {Path}", modulesPath);
        }
        
        // Загрузка сборок из директории modules, если она существует
        var assemblies = new List<Assembly>();
        if (Directory.Exists(modulesPath))
        {
            var dlls = Directory.GetFiles(modulesPath, "*.dll");
            foreach (var dll in dlls)
            {
                try
                {
                    assemblies.Add(Assembly.LoadFrom(dll));
                    _logger.LogInformation("Загружена сборка: {Dll}", Path.GetFileName(dll));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Ошибка загрузки сборки: {Dll}", dll);
                }
            }
        }
        
        // Добавляем текущую сборку
        assemblies.Add(Assembly.GetExecutingAssembly());
        
        // Поиск всех реализаций IModule
        var moduleTypes = new List<Type>();
        foreach (var assembly in assemblies)
        {
            try
            {
                var types = assembly.GetTypes()
                    .Where(t => typeof(IModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);
                moduleTypes.AddRange(types);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка при обходе типов сборки {Assembly}", assembly.FullName);
            }
        }
        
        // Создаем экземпляры модулей
        foreach (var moduleType in moduleTypes)
        {
            try
            {
                var module = (IModule)Activator.CreateInstance(moduleType)!;
                if (moduleNames.Count == 0 || moduleNames.Contains(module.Name))
                {
                    _modules.Add(module);
                    _logger.LogInformation("Обнаружен модуль: {Name}", module.Name);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ошибка создания экземпляра модуля {Type}", moduleType.Name);
            }
        }
        
        if (_modules.Count == 0)
        {
            _logger.LogWarning("Не найдено ни одного модуля");
            return _services.BuildServiceProvider();
        }
        
        // Проверка зависимостей и построение порядка запуска
        var sortedModules = TopologicalSort();
        
        // Сначала регистрируем ВСЕ службы модулей
        _logger.LogInformation("Регистрация служб всех модулей...");
        foreach (var module in sortedModules)
        {
            _logger.LogInformation("  Регистрация служб модуля: {Name}", module.Name);
            module.RegisterServices(_services);
        }
        
        // Создаем провайдер ПОСЛЕ регистрации всех служб
        var serviceProvider = _services.BuildServiceProvider();
        
        // Затем инициализируем модули (они могут использовать зарегистрированные службы)
        _logger.LogInformation("Инициализация модулей...");
        foreach (var module in sortedModules)
        {
            _logger.LogInformation("  Инициализация модуля: {Name}", module.Name);
            await module.InitializeAsync(serviceProvider);
        }
        
        _logger.LogInformation("Загрузка приложения завершена");
        
        return serviceProvider;
    }
    
    /// <summary>
    /// Топологическая сортировка модулей с учетом зависимостей
    /// </summary>
    private List<IModule> TopologicalSort()
    {
        var moduleDict = _modules.ToDictionary(m => m.Name);
        var graph = new Dictionary<string, List<string>>();
        
        // Построение графа зависимостей
        foreach (var module in _modules)
        {
            graph[module.Name] = new List<string>(module.Dependencies);
            if (module.Dependencies.Any())
            {
                _logger.LogDebug("Модуль {Name} зависит от: {Deps}", module.Name, string.Join(", ", module.Dependencies));
            }
        }
        
        // Проверка наличия всех зависимостей
        var missingDeps = graph
            .SelectMany(kv => kv.Value)
            .Where(dep => !moduleDict.ContainsKey(dep))
            .Distinct()
            .ToList();
        
        if (missingDeps.Any())
        {
            var error = $"Отсутствуют требуемые модули: {string.Join(", ", missingDeps)}";
            _logger.LogError(error);
            throw new InvalidOperationException(error);
        }
        
        // Проверка циклических зависимостей
        var visited = new HashSet<string>();
        var recursionStack = new HashSet<string>();
        
        foreach (var moduleName in graph.Keys)
        {
            if (HasCycle(moduleName, graph, visited, recursionStack))
            {
                var error = $"Обнаружен цикл в зависимостях для модуля: {moduleName}";
                _logger.LogError(error);
                throw new InvalidOperationException(error);
            }
        }
        
        // Топологическая сортировка (Kahn's algorithm)
        var inDegree = new Dictionary<string, int>();
        
        // Инициализируем все степени нулями
        foreach (var module in _modules)
        {
            inDegree[module.Name] = 0;
        }
        
        // Подсчитываем степени входа: для каждой зависимости увеличиваем счетчик модуля, который от нее зависит
        foreach (var module in _modules)
        {
            foreach (var dep in module.Dependencies)
            {
                if (inDegree.ContainsKey(module.Name))
                {
                    inDegree[module.Name]++;
                }
            }
        }
        
        _logger.LogDebug("Степени входа: {Degrees}", string.Join(", ", inDegree.Select(kv => $"{kv.Key}:{kv.Value}")));
        
        var queue = new Queue<string>(inDegree.Where(kv => kv.Value == 0).Select(kv => kv.Key));
        var sorted = new List<IModule>();
        
        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            sorted.Add(moduleDict[current]);
            _logger.LogDebug("Добавлен модуль в порядок: {Current}", current);
            
            // Находим все модули, которые зависят от current
            foreach (var module in _modules.Where(m => m.Dependencies.Contains(current)))
            {
                if (inDegree.ContainsKey(module.Name))
                {
                    inDegree[module.Name]--;
                    _logger.LogDebug("Уменьшена степень для {Module}: теперь {Degree}", module.Name, inDegree[module.Name]);
                    if (inDegree[module.Name] == 0)
                    {
                        queue.Enqueue(module.Name);
                        _logger.LogDebug("Модуль {Module} добавлен в очередь", module.Name);
                    }
                }
            }
        }
        
        if (sorted.Count != _modules.Count)
        {
            _logger.LogError("Не удалось отсортировать модули. Загружено: {Loaded}, отсортировано: {Sorted}", 
                _modules.Count, sorted.Count);
            var remaining = _modules.Select(m => m.Name).Except(sorted.Select(s => s.Name)).ToList();
            _logger.LogError("Оставшиеся модули: {Remaining}", string.Join(", ", remaining));
            throw new InvalidOperationException("Не удалось определить порядок загрузки модулей");
        }
        
        _logger.LogInformation("Порядок загрузки модулей: {Order}", string.Join(" -> ", sorted.Select(m => m.Name)));
        
        return sorted;
    }
    
    /// <summary>
    /// Проверка наличия цикла в графе зависимостей
    /// </summary>
    private bool HasCycle(string node, Dictionary<string, List<string>> graph, 
        HashSet<string> visited, HashSet<string> recursionStack)
    {
        if (recursionStack.Contains(node))
            return true;
        
        if (visited.Contains(node))
            return false;
        
        visited.Add(node);
        recursionStack.Add(node);
        
        foreach (var neighbor in graph[node])
        {
            if (HasCycle(neighbor, graph, visited, recursionStack))
                return true;
        }
        
        recursionStack.Remove(node);
        return false;
    }
}