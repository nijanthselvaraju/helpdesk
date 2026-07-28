using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.DTOs;
using TicketingSystem.API.Models;
using TicketingSystem.API.Services;
using TicketingSystem.Data;
using ClosedXML.Excel;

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

    [HttpGet("export")]
    public async Task<IActionResult> Export(
        [FromQuery] TicketStatus? status,
        [FromQuery] Priority? priority,
        [FromQuery] string? search,
        [FromQuery] int? currentUserId = null,
        [FromQuery] bool viewAll = false,
        [FromQuery] string? dateFrom = null,
        [FromQuery] string? dateTo = null)
    {
        var query = _context.Tickets
            .Include(t => t.CreatedBy).ThenInclude(u => u!.Entity)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .AsQueryable();

        if (!viewAll && currentUserId.HasValue)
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

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.Status,
                t.Priority,
                CategoryName = t.Category != null ? t.Category.Name : "",
                RequesterName = t.CreatedBy != null ? $"{t.CreatedBy.FirstName} {t.CreatedBy.LastName}".Trim() : "",
                RequesterEntity = t.CreatedBy != null && t.CreatedBy.Entity != null ? t.CreatedBy.Entity.Name : "",
                TechnicianName = t.AssignedTo != null ? $"{t.AssignedTo.FirstName} {t.AssignedTo.LastName}".Trim() : "",
                t.CreatedAt,
                ClosedAt = t.Status == "Closed" ? t.UpdatedAt : null,
            })
            .ToListAsync();

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Tickets");

        // Header row
        var headers = new[] { "#", "ID", "Title", "Status", "Priority", "Category", "Requester", "Requester Entity", "Technician", "Created", "Closed", "Days Open" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e1b4b");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        // Data rows
        for (int i = 0; i < tickets.Count; i++)
        {
            var t = tickets[i];
            var row = i + 2;
            var ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            var createdIst = TimeZoneInfo.ConvertTimeFromUtc(t.CreatedAt, ist);
            var closedIst = t.ClosedAt.HasValue ? TimeZoneInfo.ConvertTimeFromUtc(t.ClosedAt.Value, ist) : (DateTime?)null;
            var daysOpen = t.ClosedAt.HasValue
                ? Math.Max(1, (int)Math.Ceiling((t.ClosedAt.Value - t.CreatedAt).TotalDays))
                : (int?)null;

            ws.Cell(row, 1).Value = i + 1;
            ws.Cell(row, 2).Value = $"#{t.Id}";
            ws.Cell(row, 3).Value = t.Title;
            ws.Cell(row, 4).Value = t.Status;
            ws.Cell(row, 5).Value = t.Priority;
            ws.Cell(row, 6).Value = t.CategoryName;
            ws.Cell(row, 7).Value = t.RequesterName;
            ws.Cell(row, 8).Value = t.RequesterEntity;
            ws.Cell(row, 9).Value = t.TechnicianName;
            ws.Cell(row, 10).Value = createdIst.ToString("dd MMM yyyy");
            ws.Cell(row, 11).Value = closedIst.HasValue ? closedIst.Value.ToString("dd MMM yyyy") : "—";
            ws.Cell(row, 12).Value = daysOpen.HasValue ? $"{daysOpen}d" : "—";

            // Alternate row shading
            if (i % 2 == 1)
            {
                for (int c = 1; c <= 12; c++)
                    ws.Cell(row, c).Style.Fill.BackgroundColor = XLColor.FromHtml("#f8f7ff");
            }

            // Status colour
            ws.Cell(row, 4).Style.Font.FontColor = t.Status == "Open"
                ? XLColor.FromHtml("#dc2626")
                : t.Status == "Closed" ? XLColor.FromHtml("#16a34a")
                : XLColor.FromHtml("#d97706");

            // Days colour
            if (daysOpen.HasValue)
                ws.Cell(row, 12).Style.Font.FontColor = XLColor.FromHtml("#059669");
        }

        // Auto-fit columns
        ws.Columns().AdjustToContents();
        ws.Column(3).Width = Math.Min(ws.Column(3).Width, 45); // cap Title width

        // Border on whole table
        var tableRange = ws.Range(1, 1, tickets.Count + 1, 12);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        stream.Position = 0;

        var fileName = $"Tickets_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            fileName);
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