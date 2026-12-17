using CarService.Api.Auth;
using CarService.Api.Common;
using CarService.Api.Dtos;
using CarService.Api.Exceptions;
using CarService.Api.Mapping;
using CarService.DAL.Data;
using CarService.DAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CarService.Api.Controllers;

[ApiController]
[Route("api/me")]
[Authorize]
public class MeController : ControllerBase
{
    private readonly AppDbContext _db;

    public MeController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /api/me
    [HttpGet]
    [ProducesResponseType<MeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeDto>> GetMe(CancellationToken cancellationToken)
    {
        int userId = User.GetUserId();

        User user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Roles)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new NotFoundException($"Користувача з Id = {userId} не знайдено.");

        Client? client = await _db.Clients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId, cancellationToken);

        return Ok(new MeDto(
            user.Id,
            user.Email,
            user.Roles.Select(r => r.Name).ToList(),
            client?.Id,
            client?.FullName,
            client?.Phone));
    }

    // GET: /api/me/work-orders
    [HttpGet("work-orders")]
    [ProducesResponseType<PagedResult<WorkOrderListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<WorkOrderListItemDto>>> GetMyWorkOrders(
        [FromQuery] WorkOrderQuery query,
        CancellationToken cancellationToken)
    {
        int userId = User.GetUserId();

        int? clientId = await _db.Clients
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (!clientId.HasValue)
        {
            return Ok(new PagedResult<WorkOrderListItemDto>([], query.Page, query.PageSize, 0));
        }

        IQueryable<WorkOrder> ordersQuery = _db.WorkOrders
            .AsNoTracking()
            .Include(w => w.Client)
            .Include(w => w.Lines)
            .Where(w => w.ClientId == clientId.Value);

        if (query.Status.HasValue)
        {
            ordersQuery = ordersQuery.Where(w => w.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.PlateNumber))
        {
            string normalizedPlate = query.PlateNumber.Trim().ToUpper();
            ordersQuery = ordersQuery.Where(w => w.PlateNumber == normalizedPlate);
        }

        ordersQuery = query.SortDesc
            ? ordersQuery.OrderByDescending(w => w.CreatedAt).ThenByDescending(w => w.Id)
            : ordersQuery.OrderBy(w => w.CreatedAt).ThenBy(w => w.Id);

        PagedResult<WorkOrder> paged = await ordersQuery.ToPagedResultAsync(query, cancellationToken);
        return Ok(paged.Map(w => w.ToListItemDto()));
    }
}