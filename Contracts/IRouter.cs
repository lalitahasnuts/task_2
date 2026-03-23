namespace Task2.Contracts;

/// <summary>
/// Контракт роутера для обработки HTTP запросов
/// </summary>
public interface IRouter
{
    /// <summary>
    /// Обработать запрос и вернуть ответ
    /// </summary>
    Task<string> RouteAsync(string path, Dictionary<string, string>? parameters = null);
    
    /// <summary>
    /// Зарегистрировать маршрут
    /// </summary>
    void RegisterRoute(string path, Func<Dictionary<string, string>, Task<string>> handler);
}