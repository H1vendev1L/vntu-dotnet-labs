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
[Route("api/work-orders")]
[Authorize]
public class WorkOrdersController : ControllerBase
{
    private readonly AppDbContext _db;

    public WorkOrdersController(AppDbContext db)
    {
        _db = db;
    }

    // GET: /api/work-orders
    [HttpGet]
    [ProducesResponseType<PagedResult<WorkOrderListItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResult<WorkOrderListItemDto>>> GetAll(
        [FromQuery] WorkOrderQuery query,
        CancellationToken cancellationToken)
    {
        IQueryable<WorkOrder> ordersQuery = _db.WorkOrders
            .AsNoTracking()
            .Include(w => w.Client)
            .Include(w => w.Lines);

        if (!User.IsStaffOrAdmin())
        {
            int? ownClientId = await GetCurrentClientIdAsync(cancellationToken);
            if (!ownClientId.HasValue)
            {
                return Ok(new PagedResult<WorkOrderListItemDto>([], query.Page, query.PageSize, 0));
            }

            ordersQuery = ordersQuery.Where(w => w.ClientId == ownClientId.Value);
        }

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

        PagedResult<WorkOrder> pagedOrders = await ordersQuery.ToPagedResultAsync(query, cancellationToken);
        return Ok(pagedOrders.Map(w => w.ToListItemDto()));
    }

    // GET: /api/work-orders/{id}
    [HttpGet("{id:int}")]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderDetailsDto>> GetById(int id, CancellationToken cancellationToken)
    {
        WorkOrder order = await FindWorkOrderAsync(id, asNoTracking: true, cancellationToken);
        await EnsureCanAccessOrderAsync(order, cancellationToken);

        return Ok(order.ToDetailsDto());
    }

    // POST: /api/work-orders
    [HttpPost]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkOrderDetailsDto>> Create(
        CreateWorkOrderDto dto,
        CancellationToken cancellationToken)
    {
        Client client;

        if (User.IsStaffOrAdmin())
        {
            if (!dto.ClientId.HasValue)
            {
                throw new BadRequestException("Для майстра/адміністратора поле clientId є обов'язковим.");
            }

            client = await _db.Clients
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == dto.ClientId.Value, cancellationToken)
                ?? throw new NotFoundException($"Клієнта з ClientId = {dto.ClientId.Value} не знайдено.");
        }
        else
        {
            int? ownClientId = await GetCurrentClientIdAsync(cancellationToken)
                ?? throw new NotFoundException("Для поточного користувача не знайдено профіль клієнта.");

            if (dto.ClientId.HasValue && dto.ClientId.Value != ownClientId.Value)
            {
                throw new ForbiddenException("Клієнт може створювати замовлення лише для себе.");
            }

            client = await _db.Clients
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == ownClientId.Value, cancellationToken)
                ?? throw new NotFoundException("Профіль клієнта не знайдено.");
        }

        WorkOrder order = new()
        {
            ClientId = client.Id,
            CarModel = dto.CarModel.Trim(),
            PlateNumber = dto.PlateNumber.Trim().ToUpperInvariant(),
            Status = WorkOrderStatus.New,
            CreatedAt = DateTime.UtcNow
        };

        _db.WorkOrders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        order.Client = client;
        WorkOrderDetailsDto result = order.ToDetailsDto();
        return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
    }

    // POST: /api/work-orders/{id}/services  (ТІЛЬКИ Staff+; Customer -> 403 навіть для свого!)
    [HttpPost("{id:int}/services")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType<WorkOrderLineDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkOrderLineDto>> AddLine(
        int id,
        AddWorkOrderLineDto dto,
        CancellationToken cancellationToken)
    {
        WorkOrder order = await _db.WorkOrders
            .FirstOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Замовлення з Id = {id} не знайдено.");

        EnsureOrderEditable(order);

        Service service = await _db.Services
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == dto.ServiceId, cancellationToken)
            ?? throw new NotFoundException($"Послугу з ServiceId = {dto.ServiceId} не знайдено.");

        WorkOrderLine line = new()
        {
            WorkOrderId = order.Id,
            ServiceId = service.Id,
            Price = service.Price,
            Comment = CatalogMappings.NormalizeOptionalText(dto.Comment)
        };

        _db.WorkOrderLines.Add(line);
        await _db.SaveChangesAsync(cancellationToken);

        WorkOrderLineDto result = line.ToDto(service);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, result);
    }

    // PUT: /api/work-orders/{id}/services/{lineId}
    [HttpPut("{id:int}/services/{lineId:int}")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateLine(
        int id,
        int lineId,
        UpdateWorkOrderLineDto dto,
        CancellationToken cancellationToken)
    {
        WorkOrder order = await _db.WorkOrders
            .FirstOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Замовлення з Id = {id} не знайдено.");

        EnsureOrderEditable(order);

        WorkOrderLine line = await _db.WorkOrderLines
            .FirstOrDefaultAsync(l => l.Id == lineId && l.WorkOrderId == id, cancellationToken)
            ?? throw new NotFoundException($"Роботу з Id = {lineId} у замовленні #{id} не знайдено.");

        line.Comment = CatalogMappings.NormalizeOptionalText(dto.Comment);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // DELETE: /api/work-orders/{id}/services/{lineId}
    [HttpDelete("{id:int}/services/{lineId:int}")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteLine(
        int id,
        int lineId,
        CancellationToken cancellationToken)
    {
        WorkOrder order = await _db.WorkOrders
            .FirstOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Замовлення з Id = {id} не знайдено.");

        EnsureOrderEditable(order);

        WorkOrderLine line = await _db.WorkOrderLines
            .FirstOrDefaultAsync(l => l.Id == lineId && l.WorkOrderId == id, cancellationToken)
            ?? throw new NotFoundException($"Роботу з Id = {lineId} у замовленні #{id} не знайдено.");

        _db.WorkOrderLines.Remove(line);
        await _db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    // POST: /api/work-orders/{id}/start  (Staff+, New -> InProgress)
    [HttpPost("{id:int}/start")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<WorkOrderDetailsDto>> Start(int id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, WorkOrderStatus.InProgress, checkOwner: false, cancellationToken, WorkOrderStatus.New);

    // POST: /api/work-orders/{id}/complete  (Staff+, InProgress -> Done)
    [HttpPost("{id:int}/complete")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<WorkOrderDetailsDto>> Complete(int id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, WorkOrderStatus.Done, checkOwner: false, cancellationToken, WorkOrderStatus.InProgress);

    // POST: /api/work-orders/{id}/pay  (Staff+, Done -> Paid)
    [HttpPost("{id:int}/pay")]
    [Authorize(Policy = AuthorizationPolicies.StaffOrAdmin)]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<WorkOrderDetailsDto>> Pay(int id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(id, WorkOrderStatus.Paid, checkOwner: false, cancellationToken, WorkOrderStatus.Done);

    // POST: /api/work-orders/{id}/cancel  (власник / Staff+, New/InProgress -> Cancelled)
    [HttpPost("{id:int}/cancel")]
    [ProducesResponseType<WorkOrderDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<ActionResult<WorkOrderDetailsDto>> Cancel(int id, CancellationToken cancellationToken) =>
        ChangeStatusAsync(
            id,
            WorkOrderStatus.Cancelled,
            checkOwner: true,
            cancellationToken,
            WorkOrderStatus.New,
            WorkOrderStatus.InProgress);

    private async Task<ActionResult<WorkOrderDetailsDto>> ChangeStatusAsync(
        int id,
        WorkOrderStatus targetStatus,
        bool checkOwner,
        CancellationToken cancellationToken,
        params WorkOrderStatus[] allowedFromStatuses)
    {
        WorkOrder order = await FindWorkOrderAsync(id, asNoTracking: false, cancellationToken);

        if (checkOwner)
        {
            await EnsureCanAccessOrderAsync(order, cancellationToken);
        }

        if (!allowedFromStatuses.Contains(order.Status))
        {
            string allowed = string.Join(", ", allowedFromStatuses);
            throw new ConflictException(
                $"Неможливо перевести замовлення #{order.Id} зі статусу {order.Status} у {targetStatus}. Допустимі початкові статуси: {allowed}.");
        }

        order.Status = targetStatus;
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(order.ToDetailsDto());
    }

    private async Task<WorkOrder> FindWorkOrderAsync(
        int id,
        bool asNoTracking,
        CancellationToken cancellationToken)
    {
        IQueryable<WorkOrder> query = _db.WorkOrders
            .Include(w => w.Client)
            .Include(w => w.Lines)
                .ThenInclude(l => l.Service);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(w => w.Id == id, cancellationToken)
            ?? throw new NotFoundException($"Замовлення з Id = {id} не знайдено.");
    }

    private Task<int?> GetCurrentClientIdAsync(CancellationToken cancellationToken)
    {
        int userId = User.GetUserId();
        return _db.Clients
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task EnsureCanAccessOrderAsync(WorkOrder order, CancellationToken cancellationToken)
    {
        if (User.IsStaffOrAdmin())
        {
            return;
        }

        int? ownClientId = await GetCurrentClientIdAsync(cancellationToken);
        if (!ownClientId.HasValue || order.ClientId != ownClientId.Value)
        {
            throw new ForbiddenException("Ви не маєте доступу до чужого замовлення.");
        }
    }

    private static void EnsureOrderEditable(WorkOrder order)
    {
        if (order.Status is not (WorkOrderStatus.New or WorkOrderStatus.InProgress))
        {
            throw new ConflictException(
                $"Змінювати роботи можна лише у статусах New або InProgress (поточний статус замовлення #{order.Id}: {order.Status}).");
        }
    }
}