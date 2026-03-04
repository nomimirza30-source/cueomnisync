using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using SnookerTableManagement.Infrastructure.Persistence;
using SnookerTableManagement.Core.Application.Dtos;
using SnookerTableManagement.Infrastructure.Hubs;

namespace SnookerTableManagement.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SyncController : ControllerBase
{
    private readonly SnookerDbContext _context;
    private readonly IHubContext<TableHub> _hubContext;

    public SyncController(SnookerDbContext context, IHubContext<TableHub> hubContext)
    {
        _context = context;
        _hubContext = hubContext;
    }

    [HttpGet("state")]
    public async Task<ActionResult<SyncStateDto>> GetState()
    {
        var tables = await _context.Tables
            .Select(t => new TableSyncDto 
            { 
                Id = t.Id, 
                TableNumber = t.TableNumber, 
                Status = t.Status.ToString() 
            }).ToListAsync();

        var activeSessions = await _context.Sessions
            .Where(s => s.EndTime == null)
            .Include(s => s.Items)
            .Select(s => new SessionSyncDto
            {
                Id = s.Id,
                TableId = s.TableId,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                BillingType = s.BillingType,
                TotalAmount = s.TotalAmount,
                SyncId = s.SyncId,
                Items = s.Items.Select(i => new SessionItemSyncDto
                {
                    InventoryItemId = i.InventoryItemId,
                    Quantity = i.Quantity,
                    PricePerItem = i.PricePerItem
                }).ToList()
            }).ToListAsync();

        var customers = await _context.Customers
            .Select(c => new CustomerSyncDto
            {
                Id = c.Id,
                Name = c.Name,
                Email = c.Email,
                Phone = c.Phone,
                Points = c.Points,
                CreatedAt = ((DateTimeOffset)c.CreatedAt).ToUnixTimeMilliseconds()
            }).ToListAsync();

        var reservations = await _context.Reservations
            .Select(r => new ReservationSyncDto
            {
                Id = r.Id,
                TableId = r.TableId,
                CustomerId = r.CustomerId,
                CustomerName = r.CustomerName,
                StartTime = ((DateTimeOffset)r.StartTime).ToUnixTimeMilliseconds(),
                EndTime = ((DateTimeOffset)r.EndTime).ToUnixTimeMilliseconds()
            }).ToListAsync();

        return Ok(new SyncStateDto
        {
            Tables = tables,
            ActiveSessions = activeSessions,
            Customers = customers,
            Reservations = reservations
        });
    }

    [HttpPost("sessions")]
    public async Task<ActionResult<SyncResponseDto>> SyncSessions([FromBody] List<SessionSyncDto> sessions)
    {
        var response = new SyncResponseDto();

        foreach (var sessionDto in sessions)
        {
            try
            {
                // check idempotency
                var existing = await _context.Sessions
                    .AnyAsync(s => s.SyncId == sessionDto.SyncId);

                if (existing)
                {
                    response.SyncedIds.Add(sessionDto.SyncId);
                    continue;
                }

                var session = new TableSession
                {
                    Id = sessionDto.Id == Guid.Empty ? Guid.NewGuid() : sessionDto.Id,
                    TableId = sessionDto.TableId,
                    StartTime = sessionDto.StartTime,
                    EndTime = sessionDto.EndTime,
                    BillingType = sessionDto.BillingType,
                    TotalAmount = sessionDto.TotalAmount,
                    SyncId = sessionDto.SyncId,
                    IsSynced = true
                };

                foreach (var itemDto in sessionDto.Items)
                {
                    session.Items.Add(new SessionItem
                    {
                        InventoryItemId = itemDto.InventoryItemId,
                        Quantity = itemDto.Quantity,
                        PricePerItem = itemDto.PricePerItem
                    });
                }

                _context.Sessions.Add(session);
                
                // Update Table Status if session is active
                if (session.EndTime == null)
                {
                    var table = await _context.Tables.FindAsync(session.TableId);
                    if (table != null) table.Status = Core.Domain.Enums.TableStatus.Occupied;
                    
                    await _hubContext.Clients.All.SendAsync("ReceiveTableStatusUpdate", session.TableId, "Occupied");
                    await _hubContext.Clients.All.SendAsync("OnSessionStarted", session.Id, session.TableId);
                }
                else
                {
                    var table = await _context.Tables.FindAsync(session.TableId);
                    if (table != null) table.Status = Core.Domain.Enums.TableStatus.Available;

                    await _hubContext.Clients.All.SendAsync("ReceiveTableStatusUpdate", session.TableId, "Available");
                    await _hubContext.Clients.All.SendAsync("OnSessionEnded", session.Id, session.TableId);
                }

                await _context.SaveChangesAsync();
                response.SyncedIds.Add(sessionDto.SyncId);
            }
            catch (Exception)
            {
                response.FailedIds.Add(sessionDto.SyncId);
            }
        }

        [HttpPost("customers")]
    public async Task<ActionResult<SyncResponseDto>> SyncCustomers([FromBody] List<CustomerSyncDto> customers)
    {
        var response = new SyncResponseDto();
        foreach (var cDto in customers)
        {
            try {
                var existing = await _context.Customers.FindAsync(cDto.Id);
                if (existing != null) {
                    existing.Name = cDto.Name;
                    existing.Email = cDto.Email;
                    existing.Phone = cDto.Phone;
                    existing.Points = cDto.Points;
                } else {
                    _context.Customers.Add(new Customer {
                        Id = cDto.Id,
                        Name = cDto.Name,
                        Email = cDto.Email,
                        Phone = cDto.Phone,
                        Points = cDto.Points,
                        CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(cDto.CreatedAt).DateTime
                    });
                }
                await _context.SaveChangesAsync();
                response.SyncedIds.Add(cDto.Id.ToString());
            } catch { response.FailedIds.Add(cDto.Id.ToString()); }
        }
        await _hubContext.Clients.All.SendAsync("OnDataChanged", "Customers");
        return Ok(response);
    }

    [HttpPost("reservations")]
    public async Task<ActionResult<SyncResponseDto>> SyncReservations([FromBody] List<ReservationSyncDto> reservations)
    {
        var response = new SyncResponseDto();
        foreach (var rDto in reservations)
        {
            try {
                var existing = await _context.Reservations.FindAsync(rDto.Id);
                if (existing != null) {
                    existing.TableId = rDto.TableId;
                    existing.CustomerId = rDto.CustomerId;
                    existing.CustomerName = rDto.CustomerName;
                    existing.StartTime = DateTimeOffset.FromUnixTimeMilliseconds(rDto.StartTime).DateTime;
                    existing.EndTime = DateTimeOffset.FromUnixTimeMilliseconds(rDto.EndTime).DateTime;
                } else {
                    _context.Reservations.Add(new Reservation {
                        Id = rDto.Id,
                        TableId = rDto.TableId,
                        CustomerId = rDto.CustomerId,
                        CustomerName = rDto.CustomerName,
                        StartTime = DateTimeOffset.FromUnixTimeMilliseconds(rDto.StartTime).DateTime,
                        EndTime = DateTimeOffset.FromUnixTimeMilliseconds(rDto.EndTime).DateTime,
                        IsSynced = true
                    });
                }
                await _context.SaveChangesAsync();
                response.SyncedIds.Add(rDto.Id.ToString());
            } catch { response.FailedIds.Add(rDto.Id.ToString()); }
        }
        await _hubContext.Clients.All.SendAsync("OnDataChanged", "Reservations");
        return Ok(response);
    }
}
