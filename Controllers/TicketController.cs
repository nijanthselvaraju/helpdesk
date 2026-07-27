using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.DTOs;
using TicketingSystem.API.Models;
using TicketingSystem.API.Services;
using TicketingSystem.Data;

[ApiController]
[Route("api/[controller]")]
public class TicketController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly NotificationHelper _notify;

    public TicketController(AppDbContext context, NotificationHelper notify)
    {
        _context = context;
        _notify = notify;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] TicketStatus? status,
        [FromQuery] Priority? priority,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] int? currentUserId = null,
        [FromQuery] bool scopedToUser = false,
        [FromQuery] bool viewAll = false,
        [FromQuery] string? dateFrom = null,
        [FromQuery] string? dateTo = null)
    {
        var query = _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .AsQueryable();

        if (!viewAll && currentUserId.HasValue)
            query = query.Where(t =>
                t.AssignedToUserId == currentUserId.Value ||
                t.CreatedByUserId == currentUserId.Value);
        else if (scopedToUser && currentUserId.HasValue)
            query = query.Where(t =>
                t.AssignedToUserId == currentUserId.Value ||
                t.CreatedByUserId == currentUserId.Value);

        if (status != null)
            query = query.Where(t => t.Status == status.ToString());
        if (priority != null)
            query = query.Where(t => t.Priority == priority.ToString());
        if (!string.IsNullOrEmpty(search))
            query = query.Where(t =>
                t.Title.Contains(search) ||
                t.Description.Contains(search) ||
                t.Id.ToString().Contains(search));

        // Parse date strings as plain dates, compare against date portion of CreatedAt in UTC
        // Widen by ±1 day to account for IST offset (UTC+5:30) so no edge-of-day tickets are missed
        if (!string.IsNullOrEmpty(dateFrom) && DateOnly.TryParse(dateFrom, out var fromDate))
        {
            var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-6);
            query = query.Where(t => t.CreatedAt >= fromUtc);
        }
        if (!string.IsNullOrEmpty(dateTo) && DateOnly.TryParse(dateTo, out var toDate))
        {
            var toUtc = toDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(6);
            query = query.Where(t => t.CreatedAt <= toUtc);
        }

        var totalItems = await query.CountAsync();
        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.CreatedAt,
                t.UpdatedAt,
                CategoryId = t.CategoryId,
                CategoryName = t.Category != null ? t.Category.Name : null,
                CreatedByUserId = t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? $"{t.CreatedBy.FirstName} {t.CreatedBy.LastName}" : null,
                AssignedToUserId = t.AssignedToUserId,
                AssignedToName = t.AssignedTo != null ? $"{t.AssignedTo.FirstName} {t.AssignedTo.LastName}" : null,
                CommentCount = t.Comments.Count
            })
            .ToListAsync();

        return Ok(new { totalItems, page, pageSize, data = tickets });
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .Include(t => t.Attachments)
            .Where(t => t.Id == id)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.CreatedAt,
                t.UpdatedAt,
                CategoryId = t.CategoryId,
                CategoryName = t.Category != null ? t.Category.Name : null,
                CreatedByUserId = t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? $"{t.CreatedBy.FirstName} {t.CreatedBy.LastName}" : null,
                CreatedByEmail = t.CreatedBy != null ? t.CreatedBy.Email : null,
                AssignedToUserId = t.AssignedToUserId,
                AssignedToName = t.AssignedTo != null ? $"{t.AssignedTo.FirstName} {t.AssignedTo.LastName}" : null,
                AssignedToEmail = t.AssignedTo != null ? t.AssignedTo.Email : null,
                Attachments = t.Attachments.Select(a => new
                {
                    a.Id,
                    a.FileName,
                    a.Url,
                    a.IsImage,
                    a.UploadedAt
                }).ToList()
            })
            .FirstOrDefaultAsync();

        if (ticket == null) return NotFound();
        return Ok(ticket);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTicketDto dto)
    {
        if (dto.CategoryId == null || dto.CategoryId == 0)
            return BadRequest(new { message = "Category is required to create a ticket" });

        var category = await _context.Categories.FindAsync(dto.CategoryId.Value);
        if (category == null)
            return BadRequest(new { message = "Invalid category" });

        var ticket = new Ticket
        {
            Title = dto.Title,
            Description = dto.Description,
            Status = dto.Status.ToString(),
            Priority = dto.Priority.ToString(),
            CategoryId = dto.CategoryId,
            CreatedByUserId = dto.CreatedByUserId,
            AssignedToUserId = category.AssignedUserId,
            CreatedAt = DateTime.UtcNow
        };

        if (dto.Attachments != null && dto.Attachments.Count > 0)
        {
            ticket.Attachments = dto.Attachments.Select(a => new TicketAttachment
            {
                FileName = a.FileName,
                Url = a.Url,
                IsImage = a.IsImage,
                UploadedAt = DateTime.UtcNow
            }).ToList();
        }

        _context.Tickets.Add(ticket);
        await _context.SaveChangesAsync();

        // 🔔 Notify assigned agent
        await _notify.NotifyNewTicketAsync(ticket.Id, ticket.Title, ticket.AssignedToUserId);

        return CreatedAtAction(nameof(GetById), new { id = ticket.Id }, new { id = ticket.Id });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTicketDto dto)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null) return NotFound();

        ticket.Title = dto.Title;
        ticket.Description = dto.Description;
        ticket.Status = dto.Status.ToString();
        ticket.Priority = dto.Priority.ToString();
        ticket.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        // 🔔 Notify about status change
        await _notify.NotifyTicketUpdatedAsync(ticket.Id, ticket.Status);

        return Ok(new { ticket.Id, ticket.Title, ticket.Description, ticket.Status, ticket.Priority, ticket.UpdatedAt });
    }

    [HttpPatch("{id}/assign")]
    public async Task<IActionResult> AssignTicket(int id, [FromBody] AssignTicketDto dto)
    {
        var ticket = await _context.Tickets
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();
        if (ticket.Status == "Closed")
            return BadRequest(new { message = "Cannot reassign a closed ticket. Reopen it first." });

        var technician = await _context.Users.FindAsync(dto.TechnicianUserId);
        if (technician == null)
            return BadRequest(new { message = "Technician not found" });

        ticket.AssignedToUserId = dto.TechnicianUserId;
        ticket.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        // 🔔 Notify new assignee
        await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Assigned to you");

        return Ok(new { ticket.Id, ticket.Status, ticket.AssignedToUserId, ticket.UpdatedAt });
    }

    [HttpPatch("{id}/reopen")]
    public async Task<IActionResult> ReopenTicket(int id, [FromBody] ReopenTicketDto dto)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedBy)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();
        if (ticket.Status != "Closed")
            return BadRequest(new { message = "Ticket is not closed" });

        if (dto.IsRequester)
        {
            var closedAt = ticket.UpdatedAt ?? ticket.CreatedAt;
            var hoursSinceClosed = (DateTime.UtcNow - closedAt).TotalHours;
            if (hoursSinceClosed > 48)
                return BadRequest(new { message = "Reopen window has expired. Only an Admin can reopen this ticket." });
        }

        ticket.Status = "Open";
        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        // 🔔 Notify ticket reopened
        await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Reopened");

        return Ok(new { message = "Ticket reopened successfully", ticket.Status });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTicket(int id)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null) return NotFound("Ticket not found");

        _context.Tickets.Remove(ticket);
        await _context.SaveChangesAsync();

        return Ok("Ticket deleted successfully");
    }
}

public class AssignTicketDto { public int TechnicianUserId { get; set; } }
public class ReopenTicketDto { public bool IsRequester { get; set; } }