using Microsoft.Extensions.DependencyInjection;

namespace Task2.Contracts;

/// <summary>
/// Контракт модуля расширения
/// </summary>
public interface IModule
{
    /// <summary>
    /// Имя модуля (уникальный идентификатор)
    /// </summary>
    string Name { get; }
    
    /// <summary>
    /// Список модулей, от которых зависит текущий модуль
    /// </summary>
    IReadOnlyList<string> Dependencies { get; }
    
    /// <summary>
    /// Регистрация служб модуля в контейнере DI
    /// </summary>
    /// <param name="services">Коллекция сервисов</param>
    void RegisterServices(IServiceCollection services);
    
    /// <summary>
    /// Инициализация модуля после разрешения всех зависимостей
    /// </summary>
    /// <param name="serviceProvider">Провайдер сервисов для получения зависимостей</param>
    Task InitializeAsync(IServiceProvider serviceProvider);
}