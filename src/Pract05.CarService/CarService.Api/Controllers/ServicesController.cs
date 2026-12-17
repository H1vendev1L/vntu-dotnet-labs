using CarService.Api.Dtos;
using CarService.Api.Helpers;
using CarService.Api.Mapping;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/services")]
public class ServicesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IRepairCodeFormatter _codeFormatter;

    public ServicesController(AppDbContext db, IRepairCodeFormatter codeFormatter)
    {
        _db = db;
        _codeFormatter = codeFormatter;
    }

    // GET: /api/services
    [HttpGet]
    [ProducesResponseType<List<ServiceDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ServiceDto>>> GetAll(CancellationToken cancellationToken)
    {
        List<Service> services = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);

        return Ok(services.Select(s => s.ToDto()).ToList());
    }

    // GET: /api/services/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceDto>> GetById(int id, CancellationToken cancellationToken)
    {
        Service? service = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (service is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Послугу не знайдено",
                detail: $"Послугу з Id = {id} не знайдено.");
        }

        return Ok(service.ToDto());
    }

    // GET: /api/services/by-code/{code} (бонусний маршрут)
    [HttpGet("by-code/{code}")]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceDto>> GetByCode(string code, CancellationToken cancellationToken)
    {
        string normalizedCode = _codeFormatter.Normalize(code);
        if (string.IsNullOrEmpty(normalizedCode))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Некоректний код послуги",
                detail: "Код послуги не може бути порожнім.");
        }

        string lowerCode = normalizedCode.ToLower();

        Service? service = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .FirstOrDefaultAsync(s => s.Code.ToLower() == lowerCode, cancellationToken);

        if (service is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Послугу не знайдено",
                detail: $"Послугу з кодом «{normalizedCode}» не знайдено.");
        }

        return Ok(service.ToDto());
    }

    // POST: /api/services
    [HttpPost]
    [ProducesResponseType<ServiceDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceDto>> Create(
        SaveServiceDto dto,
        CancellationToken cancellationToken)
    {
        ServiceCategory? category = await _db.ServiceCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == dto.ServiceCategoryId, cancellationToken);

        if (category is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Неіснуюча категорія",
                detail: $"Категорію з ServiceCategoryId = {dto.ServiceCategoryId} не знайдено.");
        }

        string normalizedCode = _codeFormatter.Normalize(dto.Code);
        string lowerCode = normalizedCode.ToLower();

        // Граничний випадок: перевірка унікальності коду перед збереженням, щоб уникнути 500
        bool codeExists = await _db.Services
            .AnyAsync(s => s.Code.ToLower() == lowerCode, cancellationToken);

        if (codeExists)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Конфлікт коду послуги",
                detail: $"Послуга з кодом «{normalizedCode}» уже існує.");
        }

        Service service = dto.ToEntity(normalizedCode);
        _db.Services.Add(service);
        await _db.SaveChangesAsync(cancellationToken);

        ServiceDto result = service.ToDto(category.Name);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    // PUT: /api/services/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id,
        SaveServiceDto dto,
        CancellationToken cancellationToken)
    {
        Service? service = await _db.Services
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (service is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Послугу не знайдено",
                detail: $"Послугу з Id = {id} не знайдено.");
        }

        bool categoryExists = await _db.ServiceCategories
            .AnyAsync(c => c.Id == dto.ServiceCategoryId, cancellationToken);

        if (!categoryExists)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Неіснуюча категорія",
                detail: $"Категорію з ServiceCategoryId = {dto.ServiceCategoryId} не знайдено.");
        }

        string normalizedCode = _codeFormatter.Normalize(dto.Code);
        string lowerCode = normalizedCode.ToLower();

        // Обов'язково виключаємо поточний Id (s.Id != id), щоб дозволити оновлення ціни без зміни коду
        bool duplicateCode = await _db.Services
            .AnyAsync(s => s.Id != id && s.Code.ToLower() == lowerCode, cancellationToken);

        if (duplicateCode)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Конфлікт коду послуги",
                detail: $"Інша послуга вже використовує код «{normalizedCode}».");
        }

        service.UpdateFrom(dto, normalizedCode);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: /api/services/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Service? service = await _db.Services
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (service is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Послугу не знайдено",
                detail: $"Послугу з Id = {id} не знайдено.");
        }

        _db.Services.Remove(service);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
