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
[Route("api/clients")]
[Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
public class ClientsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ClientsController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /api/clients?page=1&pageSize=10
    [HttpGet]
    [ProducesResponseType<PagedResult<ClientDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResult<ClientDto>>> GetAll(
        [FromQuery] PageQuery query,
        CancellationToken cancellationToken)
    {
        IQueryable<Client> clientsQuery = _db.Clients
            .AsNoTracking()
            .OrderBy(c => c.FullName)
            .ThenBy(c => c.Id);

        PagedResult<Client> paged = await clientsQuery.ToPagedResultAsync(query, cancellationToken);
        return Ok(paged.Map(c => new ClientDto(c.Id, c.UserId, c.FullName, c.Phone)));
    }

    // GET: /api/clients/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<ClientDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClientDto>> GetById(int id, CancellationToken cancellationToken)
    {
        Client client = await _db.Clients
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Клієнта з Id = {id} не знайдено.");

        return Ok(new ClientDto(client.Id, client.UserId, client.FullName, client.Phone));
    }

    // GET: /api/clients/{id}/work-orders
    [HttpGet("{id:int}/work-orders")]
    [ProducesResponseType<PagedResult<WorkOrderListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResult<WorkOrderListItemDto>>> GetClientWorkOrders(
        int id,
        [FromQuery] WorkOrderQuery query,
        CancellationToken cancellationToken)
    {
        bool clientExists = await _db.Clients
            .AnyAsync(c => c.Id == id, cancellationToken);

        if (!clientExists)
        {
            throw new NotFoundException($"Клієнта з Id = {id} не знайдено.");
        }

        IQueryable<WorkOrder> ordersQuery = _db.WorkOrders
            .AsNoTracking()
            .Include(w => w.Client)
            .Include(w => w.Lines)
            .Where(w => w.ClientId == id);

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