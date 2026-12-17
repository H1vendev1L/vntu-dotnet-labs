using CarService.Api.Helpers;
using CarService.DAL.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

namespace CarService.Api;

public class Program
{
    public static void Main(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        // Контролери та генерація OpenAPI-документа
        builder.Services.AddControllers();
        builder.Services.AddOpenApi();

        // Стандартизовані відповіді про помилки у форматі RFC 9457 (ProblemDetails)
        builder.Services.AddProblemDetails();

        // Реєстрація EF Core DbContext для SQLite
        string? connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        builder.Services.AddDbContext<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        // Бонусна власна служба DI (без слова "Service" у назві, щоб не плутати із сутністю Service).
        // Час життя: Singleton — клас не зберігає стану (stateless), не залежить від AppDbContext
        // і є потокобезпечним, тому один екземпляр безпечно перевикористовується всіма HTTP-запитами.
        builder.Services.AddSingleton<IRepairCodeFormatter, RepairCodeFormatter>();

        WebApplication app = builder.Build();

        // Глобальна обробка неперехоплених винятків через ProblemDetails
        app.UseExceptionHandler();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.UseHttpsRedirection();
        app.UseAuthorization();
        app.MapControllers();

        app.Run();
    }
}