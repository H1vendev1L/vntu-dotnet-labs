using CarService.Api.Auth;
using CarService.Api.Common;
using CarService.Api.Dtos;
using CarService.Api.Exceptions;
using CarService.Api.Helpers;
using CarService.Api.Mapping;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Authorization;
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

    // GET: /api/services?categoryId=1&search=заміна&sortBy=price&sortDesc=true&page=1&pageSize=10
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType<PagedResult<ServiceListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ServiceListItemDto>>> GetAll(
        [FromQuery] ServiceQuery query,
        CancellationToken cancellationToken)
    {
        IQueryable<Service> servicesQuery = _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory);

        if (query.CategoryId.HasValue)
        {
            servicesQuery = servicesQuery.Where(s => s.ServiceCategoryId == query.CategoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string pattern = query.Search.Trim().ToLower();
            servicesQuery = servicesQuery.Where(s =>
                s.Name.ToLower().Contains(pattern) ||
                s.Code.ToLower().Contains(pattern));
        }

        string sortKey = query.SortBy?.Trim().ToLowerInvariant() ?? "code";
        servicesQuery = (sortKey, query.SortDesc) switch
        {
            ("price", false) => servicesQuery.OrderBy(s => (double)s.Price).ThenBy(s => s.Code),
            ("price", true) => servicesQuery.OrderByDescending(s => (double)s.Price).ThenBy(s => s.Code),
            ("normhours", false) => servicesQuery.OrderBy(s => (double)s.NormHours).ThenBy(s => s.Code),
            ("normhours", true) => servicesQuery.OrderByDescending(s => (double)s.NormHours).ThenBy(s => s.Code),
            (_, true) => servicesQuery.OrderByDescending(s => s.Code),
            _ => servicesQuery.OrderBy(s => s.Code)
        };

        PagedResult<Service> pagedEntities = await servicesQuery.ToPagedResultAsync(query, cancellationToken);
        return Ok(pagedEntities.Map(s => s.ToListItemDto()));
    }

    // GET: /api/services/{id}
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    [ProducesResponseType<ServiceDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceDetailsDto>> GetById(int id, CancellationToken cancellationToken)
    {
        Service service = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Послугу з Id = {id} не знайдено.");

        return Ok(service.ToDetailsDto());
    }

    // GET: /api/services/by-code/{code}
    [HttpGet("by-code/{code}")]
    [AllowAnonymous]
    [ProducesResponseType<ServiceDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceDetailsDto>> GetByCode(string code, CancellationToken cancellationToken)
    {
        string normalizedCode = _codeFormatter.Normalize(code);
        if (string.IsNullOrEmpty(normalizedCode))
        {
            throw new BadRequestException("Код послуги не може бути порожнім.");
        }

        string lowerCode = normalizedCode.ToLower();

        Service service = await _db.Services
            .AsNoTracking()
            .Include(s => s.ServiceCategory)
            .FirstOrDefaultAsync(s => s.Code.ToLower() == lowerCode, cancellationToken)
            ?? throw new NotFoundException($"Послугу з кодом «{normalizedCode}» не знайдено.");

        return Ok(service.ToDetailsDto());
    }

    // POST: /api/services
    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ServiceDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServiceDetailsDto>> Create(
        SaveServiceDto dto,
        CancellationToken cancellationToken)
    {
        ServiceCategory category = await _db.ServiceCategories
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == dto.ServiceCategoryId, cancellationToken)
            ?? throw new NotFoundException($"Категорію з ServiceCategoryId = {dto.ServiceCategoryId} не знайдено.");

        string normalizedCode = _codeFormatter.Normalize(dto.Code);
        string lowerCode = normalizedCode.ToLower();

        bool codeExists = await _db.Services
            .AnyAsync(s => s.Code.ToLower() == lowerCode, cancellationToken);

        if (codeExists)
        {
            throw new ConflictException($"Послуга з кодом «{normalizedCode}» уже існує.");
        }

        Service service = dto.ToEntity(normalizedCode);
        _db.Services.Add(service);
        await _db.SaveChangesAsync(cancellationToken);

        ServiceDetailsDto result = service.ToDetailsDto(category.Name);
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    // PUT: /api/services/{id}
    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        int id,
        SaveServiceDto dto,
        CancellationToken cancellationToken)
    {
        Service service = await _db.Services
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Послугу з Id = {id} не знайдено.");

        bool categoryExists = await _db.ServiceCategories
            .AnyAsync(c => c.Id == dto.ServiceCategoryId, cancellationToken);

        if (!categoryExists)
        {
            throw new NotFoundException($"Категорію з ServiceCategoryId = {dto.ServiceCategoryId} не знайдено.");
        }

        string normalizedCode = _codeFormatter.Normalize(dto.Code);
        string lowerCode = normalizedCode.ToLower();

        bool duplicateCode = await _db.Services
            .AnyAsync(s => s.Id != id && s.Code.ToLower() == lowerCode, cancellationToken);

        if (duplicateCode)
        {
            throw new ConflictException($"Інша послуга вже використовує код «{normalizedCode}».");
        }

        service.UpdateFrom(dto, normalizedCode);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: /api/services/{id}
    [HttpDelete("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        Service service = await _db.Services
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Послугу з Id = {id} не знайдено.");

        _db.Services.Remove(service);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }
}