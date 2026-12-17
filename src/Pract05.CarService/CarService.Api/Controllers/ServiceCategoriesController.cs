using CarService.Api.Dtos;
using CarService.Api.Mapping;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/service-categories")]
public class ServiceCategoriesController : ControllerBase
{
    private readonly AppDbContext _db;

    public ServiceCategoriesController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /api/service-categories
    [HttpGet]
    [ProducesResponseType<List<ServiceCategoryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ServiceCategoryDto>>> GetAll(CancellationToken cancellationToken)
    {
        List<ServiceCategory> categories = await _db.ServiceCategories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

        return Ok(categories.Select(c => c.ToDto()).ToList());
    }

    // GET: /api/service-categories/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<ServiceCategoryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceCategoryDto>> GetById(int id, CancellationToken cancellationToken)
    {
        ServiceCategory? category = await _db.ServiceCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (category is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Категорію не знайдено",
                detail: $"Категорію з Id = {id} не знайдено.");
        }

        return Ok(category.ToDto());
    }

    // GET: /api/service-categories/{id}/services
    [HttpGet("{id:int}/services")]
    [ProducesResponseType<List<ServiceDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<List<ServiceDto>>> GetServicesByCategory(
        int id,
        CancellationToken cancellationToken)
    {
        bool categoryExists = await _db.ServiceCategories
            .AnyAsync(c => c.Id == id, cancellationToken);

        if (!categoryExists)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Категорію не знайдено",
                detail: $"Категорію з Id = {id} не знайдено.");
        }

        List<Service> services = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .Where(s => s.ServiceCategoryId == id)
            .OrderBy(s => s.Code)
            .ToListAsync(cancellationToken);

        return Ok(services.Select(s => s.ToDto()).ToList());
    }

    // POST: /api/service-categories
    [HttpPost]
    [ProducesResponseType<ServiceCategoryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceCategoryDto>> Create(
        SaveServiceCategoryDto dto,
        CancellationToken cancellationToken)
    {
        string normalizedName = dto.Name.Trim().ToLower();

        bool nameExists = await _db.ServiceCategories
            .AnyAsync(c => c.Name.ToLower() == normalizedName, cancellationToken);

        if (nameExists)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Конфлікт назви категорії",
                detail: $"Категорія з назвою «{dto.Name.Trim()}» уже існує.");
        }

        ServiceCategory category = dto.ToEntity();
        _db.ServiceCategories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);

        ServiceCategoryDto result = category.ToDto();
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    // PUT: /api/service-categories/{id}
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id,
        SaveServiceCategoryDto dto,
        CancellationToken cancellationToken)
    {
        ServiceCategory? category = await _db.ServiceCategories
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (category is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Категорію не знайдено",
                detail: $"Категорію з Id = {id} не знайдено.");
        }

        string normalizedName = dto.Name.Trim().ToLower();

        bool duplicateName = await _db.ServiceCategories
            .AnyAsync(c => c.Id != id && c.Name.ToLower() == normalizedName, cancellationToken);

        if (duplicateName)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Конфлікт назви категорії",
                detail: $"Інша категорія вже має назву «{dto.Name.Trim()}».");
        }

        category.UpdateFrom(dto);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: /api/service-categories/{id}
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        ServiceCategory? category = await _db.ServiceCategories
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

        if (category is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Категорію не знайдено",
                detail: $"Категорію з Id = {id} не знайдено.");
        }

        bool hasServices = await _db.Services
            .AnyAsync(s => s.ServiceCategoryId == id, cancellationToken);

        if (hasServices)
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Неможливо видалити категорію",
                detail: $"Категорія «{category.Name}» містить прив'язані послуги. Спочатку видаліть або перенесіть їх.");
        }

        _db.ServiceCategories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}
