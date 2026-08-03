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
        [FromQuery] string? dateTo = null,
        [FromQuery] string? approvalStatus = null)
    {
        var query = _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .AsQueryable();

        if (!viewAll && currentUserId.HasValue)
            query = query.Where(t =>
                t.AssignedToUserId == currentUserId.Value ||
                t.CreatedByUserId == currentUserId.Value ||
                t.ApproverUserId == currentUserId.Value);
        else if (scopedToUser && currentUserId.HasValue)
            query = query.Where(t =>
                t.AssignedToUserId == currentUserId.Value ||
                t.CreatedByUserId == currentUserId.Value ||
                t.ApproverUserId == currentUserId.Value);

        if (status.HasValue)
            query = query.Where(t => t.Status == status.Value.ToString());
        if (priority.HasValue)
            query = query.Where(t => t.Priority == priority.Value.ToString());
        if (!string.IsNullOrEmpty(approvalStatus))
            query = query.Where(t => t.ApprovalStatus == approvalStatus);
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
                t.ApprovalStatus,
                t.ApprovalType,
                t.CreatedAt,
                t.UpdatedAt,
                CategoryId = t.CategoryId,
                CategoryName = t.Category != null ? t.Category.Name : null,
                CreatedByUserId = t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? $"{t.CreatedBy.FirstName} {t.CreatedBy.LastName}" : null,
                AssignedToUserId = t.AssignedToUserId,
                AssignedToName = t.AssignedTo != null ? $"{t.AssignedTo.FirstName} {t.AssignedTo.LastName}" : null,
                t.ApproverUserId,
                CommentCount = t.Comments.Count
            })
            .ToListAsync();

        return Ok(new { totalItems, page, pageSize, data = tickets });
    }

    // GET: api/ticket/pending-approvals?approverId=X
    // Returns all tickets awaiting approval by a specific user
    [HttpGet("pending-approvals")]
    public async Task<IActionResult> GetPendingApprovals([FromQuery] int approverId)
    {
        var tickets = await _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .Where(t => t.ApproverUserId == approverId && t.Status == "PendingApproval")
            .OrderByDescending(t => t.UpdatedAt ?? t.CreatedAt)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.Status,
                t.Priority,
                t.ApprovalStatus,
                t.ApprovalType,
                t.CreatedAt,
                t.UpdatedAt,
                CategoryName = t.Category != null ? t.Category.Name : null,
                CreatedByName = t.CreatedBy != null ? $"{t.CreatedBy.FirstName} {t.CreatedBy.LastName}" : null,
                AssignedToName = t.AssignedTo != null ? $"{t.AssignedTo.FirstName} {t.AssignedTo.LastName}" : null,
            })
            .ToListAsync();

        return Ok(tickets);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var ticket = await _context.Tickets
            .Include(t => t.CreatedBy)
            .Include(t => t.AssignedTo)
            .Include(t => t.Category)
            .Include(t => t.Attachments)
            .Include(t => t.Approver)
            .Where(t => t.Id == id)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.Description,
                t.Status,
                t.Priority,
                t.ApprovalStatus,
                t.ApprovalType,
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
                t.ApproverUserId,
                ApproverName = t.Approver != null ? $"{t.Approver.FirstName} {t.Approver.LastName}" : null,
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

        var category = await _context.Categories
            .Include(c => c.EntityAssignments)
            .FirstOrDefaultAsync(c => c.Id == dto.CategoryId.Value);

        if (category == null)
            return BadRequest(new { message = "Invalid category" });

        // Resolve requester's entity
        int? entityId = null;
        int? assignedToUserId = category.AssignedUserId; // fallback
        int? approverUserId = category.ApproverId;       // fallback

        if (dto.CreatedByUserId.HasValue)
        {
            var requester = await _context.Users
                .Include(u => u.Entity)
                .FirstOrDefaultAsync(u => u.Id == dto.CreatedByUserId.Value);

            if (requester?.EntityId != null)
            {
                entityId = requester.EntityId;

                // Look up entity-specific assignment
                var assignment = category.EntityAssignments
                    .FirstOrDefault(a => a.EntityId == requester.EntityId && a.IsActive);

                if (assignment != null)
                {
                    assignedToUserId = assignment.AssignedUserId;
                    if (assignment.ApproverId.HasValue)
                        approverUserId = assignment.ApproverId;
                }
            }
        }

        // Determine initial status based on ApprovalType
        var initialStatus = category.ApprovalType == ApprovalType.BeforeWork
            ? TicketStatus.PendingApproval.ToString()
            : TicketStatus.Open.ToString();

        var ticket = new Ticket
        {
            Title = dto.Title,
            Description = dto.Description,
            Status = initialStatus,
            Priority = dto.Priority.ToString(),
            ApprovalType = category.ApprovalType.ToString(),
            ApprovalStatus = ApprovalStatus.NotRequired.ToString(),
            CategoryId = dto.CategoryId,
            EntityId = entityId,
            CreatedByUserId = dto.CreatedByUserId,
            // BeforeWork: don't assign technician yet — assign after approval
            AssignedToUserId = category.ApprovalType == ApprovalType.BeforeWork ? null : assignedToUserId,
            ApproverUserId = approverUserId,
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

        if (category.ApprovalType == ApprovalType.BeforeWork)
        {
            // Notify approver immediately
            await _notify.NotifyApprovalRequiredAsync(ticket.Id, ticket.Title, approverUserId);
        }
        else
        {
            // Notify assigned technician
            await _notify.NotifyNewTicketAsync(ticket.Id, ticket.Title, assignedToUserId);
        }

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
        await _notify.NotifyTicketUpdatedAsync(ticket.Id, ticket.Status);

        return Ok(new { ticket.Id, ticket.Title, ticket.Description, ticket.Status, ticket.Priority, ticket.UpdatedAt });
    }

    // PATCH: api/ticket/{id}/markdone
    // Technician marks work complete
    [HttpPatch("{id}/markdone")]
    public async Task<IActionResult> MarkDone(int id, [FromBody] MarkDoneDto dto)
    {
        var ticket = await _context.Tickets
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();
        if (ticket.Status == "Closed" || ticket.Status == "Cancelled")
            return BadRequest(new { message = "Ticket is already closed" });
        if (ticket.ApprovalType == "BeforeWork" && ticket.Status != "InProgress")
            return BadRequest(new { message = "Ticket must be In Progress to mark as done" });

        if (ticket.ApprovalType == "AfterWork")
        {
            // Needs approval after work
            ticket.Status = TicketStatus.PendingApproval.ToString();
            ticket.ApprovalStatus = ApprovalStatus.NotRequired.ToString(); // fresh submission
            ticket.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            // Post system comment
            await PostSystemComment(ticket.Id, $"🔔 Work marked as done by technician. Awaiting approval.");

            // Notify approver
            await _notify.NotifyApprovalRequiredAsync(ticket.Id, ticket.Title, ticket.ApproverUserId);
        }
        else
        {
            // No approval needed — close directly
            ticket.Status = TicketStatus.Closed.ToString();
            ticket.ApprovalStatus = ApprovalStatus.NotRequired.ToString();
            ticket.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            await PostSystemComment(ticket.Id, "✅ Ticket closed by technician.");
            await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Closed");
        }

        return Ok(new { ticket.Status, ticket.ApprovalStatus });
    }

    // PATCH: api/ticket/{id}/approve
    // Approver approves the ticket
    [HttpPatch("{id}/approve")]
    public async Task<IActionResult> Approve(int id, [FromBody] ApproveRejectDto dto)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null) return NotFound();
        if (ticket.Status != "PendingApproval")
            return BadRequest(new { message = "Ticket is not awaiting approval" });
        if (ticket.ApproverUserId != dto.UserId)
            return BadRequest(new { message = "You are not the approver for this ticket" });

        ticket.ApprovalStatus = ApprovalStatus.Approved.ToString();
        ticket.ApprovedByUserId = dto.UserId;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (ticket.ApprovalType == "BeforeWork")
        {
            // Assign technician and move to Open/Assigned
            ticket.Status = TicketStatus.Open.ToString();

            // Resolve technician from entity assignment
            var category = await _context.Categories
                .Include(c => c.EntityAssignments)
                .FirstOrDefaultAsync(c => c.Id == ticket.CategoryId);

            if (category != null)
            {
                var assignment = category.EntityAssignments
                    .FirstOrDefault(a => a.EntityId == ticket.EntityId && a.IsActive);
                ticket.AssignedToUserId = assignment?.AssignedUserId ?? category.AssignedUserId;
            }

            await _context.SaveChangesAsync();
            await PostSystemComment(ticket.Id, "✅ Pre-approval granted. Ticket assigned to technician.");
            await _notify.NotifyNewTicketAsync(ticket.Id, ticket.Title, ticket.AssignedToUserId);
        }
        else
        {
            // AfterWork — close the ticket
            ticket.Status = TicketStatus.Closed.ToString();
            await _context.SaveChangesAsync();
            await PostSystemComment(ticket.Id, "✅ Ticket approved and closed.");
            await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Approved and Closed");
        }

        return Ok(new { ticket.Status, ticket.ApprovalStatus });
    }

    // PATCH: api/ticket/{id}/reject
    // Approver rejects the ticket
    [HttpPatch("{id}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] ApproveRejectDto dto)
    {
        var ticket = await _context.Tickets.FindAsync(id);
        if (ticket == null) return NotFound();
        if (ticket.Status != "PendingApproval")
            return BadRequest(new { message = "Ticket is not awaiting approval" });
        if (ticket.ApproverUserId != dto.UserId)
            return BadRequest(new { message = "You are not the approver for this ticket" });
        if (string.IsNullOrWhiteSpace(dto.Reason))
            return BadRequest(new { message = "Rejection reason is required" });

        ticket.ApprovalStatus = ApprovalStatus.Rejected.ToString();
        ticket.ApprovedByUserId = dto.UserId;
        ticket.UpdatedAt = DateTime.UtcNow;

        if (ticket.ApprovalType == "BeforeWork")
        {
            // Pre-approval rejected — cancel the ticket permanently
            ticket.Status = TicketStatus.Cancelled.ToString();
            await _context.SaveChangesAsync();
            await PostSystemComment(ticket.Id, $"❌ Request rejected. Reason: {dto.Reason}");
            await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Rejected");
        }
        else
        {
            // Post-approval rejected — reopen to In Progress
            ticket.Status = TicketStatus.InProgress.ToString();
            ticket.ApprovalStatus = ApprovalStatus.Rejected.ToString();
            await _context.SaveChangesAsync();
            await PostSystemComment(ticket.Id, $"❌ Approval rejected. Reason: {dto.Reason}\nPlease resolve and resubmit.");
            await _notify.NotifyTicketUpdatedAsync(ticket.Id, "Approval Rejected — needs rework");
        }

        return Ok(new { ticket.Status, ticket.ApprovalStatus });
    }

    [HttpPatch("{id}/assign")]
    public async Task<IActionResult> AssignTicket(int id, [FromBody] AssignTicketDto dto)
    {
        var ticket = await _context.Tickets
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();
        if (ticket.Status == "Closed" || ticket.Status == "Cancelled")
            return BadRequest(new { message = "Cannot reassign a closed ticket. Reopen it first." });

        var technician = await _context.Users.FindAsync(dto.TechnicianUserId);
        if (technician == null)
            return BadRequest(new { message = "Technician not found" });

        ticket.AssignedToUserId = dto.TechnicianUserId;
        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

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
        if (ticket.Status != "Closed" && ticket.Status != "Cancelled")
            return BadRequest(new { message = "Ticket is not closed" });

        if (dto.IsRequester)
        {
            var closedAt = ticket.UpdatedAt ?? ticket.CreatedAt;
            var hoursSinceClosed = (DateTime.UtcNow - closedAt).TotalHours;
            if (hoursSinceClosed > 48)
                return BadRequest(new { message = "Reopen window has expired. Only an Admin can reopen this ticket." });
        }

        ticket.Status = TicketStatus.Open.ToString();
        ticket.ApprovalStatus = ApprovalStatus.NotRequired.ToString();
        ticket.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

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

        if (status.HasValue) query = query.Where(t => t.Status == status.Value.ToString());
        if (priority.HasValue) query = query.Where(t => t.Priority == priority.Value.ToString());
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
                t.ApprovalStatus,
                t.ApprovalType,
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

        var headers = new[] { "#", "ID", "Title", "Status", "Approval", "Priority", "Category", "Requester", "Entity", "Technician", "Created", "Closed", "Days Open" };
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1e1b4b");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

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
            ws.Cell(row, 5).Value = t.ApprovalStatus;
            ws.Cell(row, 6).Value = t.Priority;
            ws.Cell(row, 7).Value = t.CategoryName;
            ws.Cell(row, 8).Value = t.RequesterName;
            ws.Cell(row, 9).Value = t.RequesterEntity;
            ws.Cell(row, 10).Value = t.TechnicianName;
            ws.Cell(row, 11).Value = createdIst.ToString("dd MMM yyyy");
            ws.Cell(row, 12).Value = closedIst.HasValue ? closedIst.Value.ToString("dd MMM yyyy") : "—";
            ws.Cell(row, 13).Value = daysOpen.HasValue ? $"{daysOpen}d" : "—";

            if (i % 2 == 1)
                for (int c = 1; c <= 13; c++)
                    ws.Cell(row, c).Style.Fill.BackgroundColor = XLColor.FromHtml("#f8f7ff");

            ws.Cell(row, 4).Style.Font.FontColor = t.Status == "Open"
                ? XLColor.FromHtml("#dc2626")
                : t.Status == "Closed" ? XLColor.FromHtml("#16a34a")
                : t.Status == "PendingApproval" ? XLColor.FromHtml("#7c3aed")
                : t.Status == "Cancelled" ? XLColor.FromHtml("#6b7280")
                : XLColor.FromHtml("#d97706");

            if (daysOpen.HasValue)
                ws.Cell(row, 13).Style.Font.FontColor = XLColor.FromHtml("#059669");
        }

        ws.Columns().AdjustToContents();
        ws.Column(3).Width = Math.Min(ws.Column(3).Width, 45);

        var tableRange = ws.Range(1, 1, tickets.Count + 1, 13);
        tableRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        tableRange.Style.Border.InsideBorder = XLBorderStyleValues.Hair;

        using var stream = new MemoryStream();
        wb.SaveAs(stream);
        stream.Position = 0;

        return File(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Tickets_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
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

    // ── Helpers ───────────────────────────────────────────────────────────────

    private async Task PostSystemComment(int ticketId, string message)
    {
        var systemComment = new TicketComment
        {
            TicketId = ticketId,
            Message = message,
            UserId = 1, // System user — SuperAdmin Id=1 as fallback
            CreatedAt = DateTime.UtcNow,
            IsSystemMessage = true
        };
        _context.TicketComments.Add(systemComment);
        await _context.SaveChangesAsync();
    }
}

// ── DTOs ──────────────────────────────────────────────────────────────────────
public class AssignTicketDto { public int TechnicianUserId { get; set; } }
public class ReopenTicketDto { public bool IsRequester { get; set; } }
public class MarkDoneDto { public int UserId { get; set; } }
public class ApproveRejectDto
{
    public int UserId { get; set; }
    public string? Reason { get; set; }
}
