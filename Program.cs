using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Task2.Core;
using Task2.Contracts;

namespace Task2;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Загрузка модульного приложения ===\n");
        
        // Настройка DI контейнера
        var services = new ServiceCollection();
        
        // Настройка логирования
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Debug);
        });
        
        // Создаем провайдер для получения логгера
        var tempProvider = services.BuildServiceProvider();
        var logger = tempProvider.GetRequiredService<ILogger<Program>>();
        
        try
        {
            // Создаем загрузчик вручную, передавая IServiceCollection
            var bootstrapper = new ApplicationBootstrapper(services, logger);
            
            // Загрузка модулей
            var modulesToLoad = args.Length > 0 ? args.ToList() : new List<string>();
            
            if (modulesToLoad.Count > 0)
            {
                logger.LogInformation("Загрузка выбранных модулей: {Modules}", string.Join(", ", modulesToLoad));
            }
            else
            {
                logger.LogInformation("Загрузка всех доступных модулей");
            }
            
            // Получаем serviceProvider после загрузки модулей
            var serviceProvider = await bootstrapper.LoadModulesAsync(
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "modules"),
                modulesToLoad);
            
            // Получаем роутер из того же провайдера, который использовался для инициализации
            var router = serviceProvider.GetService<IRouter>();
            
            if (router != null)
            {
                Console.WriteLine("\n=== Тестирование роутера ===\n");
                
                // Тестируем маршруты
                var testPaths = new[]
                {
                    "/",
                    "/hello/World",
                    "/status",
                    "/nonexistent"
                };
                
                foreach (var path in testPaths)
                {
                    var result = await router.RouteAsync(path);
                    Console.WriteLine($"{path} -> {result}");
                }
            }
            else
            {
                Console.WriteLine("\nРоутер не загружен. Убедитесь, что загружен модуль роутера.");
            }
            
            Console.WriteLine("\n=== Приложение успешно запущено ===");
            
            // Держим приложение открытым
            Console.WriteLine("\nНажмите Enter для выхода...");
            Console.ReadLine();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ошибка при запуске приложения");
            Console.WriteLine($"\nОШИБКА: {ex.Message}");
            Console.ReadLine();
        }
    }
}