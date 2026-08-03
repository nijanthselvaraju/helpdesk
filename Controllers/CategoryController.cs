using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CategoryController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CategoryController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/category
        // Returns all categories with ticket counts and entity assignment summary
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var categories = await _context.Categories
                .Include(c => c.AssignedUser)
                .Include(c => c.Approver)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.Entity)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.AssignedUser)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.Approver)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.Description,
                    c.IsActive,
                    c.ApprovalType,
                    c.AssignedUserId,
                    AssignedUserName = c.AssignedUser != null
                        ? $"{c.AssignedUser.FirstName} {c.AssignedUser.LastName}"
                        : null,
                    AssignedUserEmail = c.AssignedUser != null ? c.AssignedUser.Email : null,
                    ApproverId = c.ApproverId,
                    ApproverName = c.Approver != null
                        ? $"{c.Approver.FirstName} {c.Approver.LastName}"
                        : null,
                    TicketCount = _context.Tickets.Count(t => t.CategoryId == c.Id),
                    EntityAssignments = c.EntityAssignments.Select(a => new
                    {
                        a.Id,
                        a.EntityId,
                        EntityName = a.Entity != null ? a.Entity.Name : null,
                        a.AssignedUserId,
                        AssignedUserName = a.AssignedUser != null
                            ? $"{a.AssignedUser.FirstName} {a.AssignedUser.LastName}"
                            : null,
                        AssignedUserEmail = a.AssignedUser != null ? a.AssignedUser.Email : null,
                        a.ApproverId,
                        ApproverName = a.Approver != null
                            ? $"{a.Approver.FirstName} {a.Approver.LastName}"
                            : null,
                        a.IsActive,
                        a.AutoCloseAfterDays
                    }).ToList()
                })
                .ToListAsync();

            return Ok(categories);
        }

        // GET: api/category/entity/{entityId}
        // Returns only active categories available for a specific entity
        [HttpGet("entity/{entityId}")]
        public async Task<IActionResult> GetByEntity(int entityId)
        {
            // Get categories that have an active assignment for this entity
            var assigned = await _context.CategoryEntityAssignments
                .Where(a => a.EntityId == entityId && a.IsActive)
                .Include(a => a.Category)
                .Where(a => a.Category != null && a.Category.IsActive)
                .Select(a => new
                {
                    a.Category!.Id,
                    a.Category.Name,
                    a.Category.Description,
                    a.Category.ApprovalType,
                    AssignedUserId = a.AssignedUserId,
                    ApproverId = a.ApproverId,
                    a.AutoCloseAfterDays
                })
                .ToListAsync();

            return Ok(assigned);
        }

        // GET: api/category/{id}
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var category = await _context.Categories
                .Include(c => c.AssignedUser)
                .Include(c => c.Approver)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.Entity)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.AssignedUser)
                .Include(c => c.EntityAssignments).ThenInclude(a => a.Approver)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null) return NotFound();
            return Ok(category);
        }

        // POST: api/category
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCategoryDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Category name is required" });

            var assignedUser = await _context.Users.FindAsync(dto.AssignedUserId);
            if (assignedUser == null)
                return BadRequest(new { message = "Assigned user not found" });

            if (dto.ApproverId.HasValue)
            {
                var approver = await _context.Users.FindAsync(dto.ApproverId.Value);
                if (approver == null)
                    return BadRequest(new { message = "Approver not found" });
            }

            if (!Enum.TryParse<ApprovalType>(dto.ApprovalType, out var approvalType))
                approvalType = ApprovalType.NoApproval;

            var category = new Category
            {
                Name = dto.Name,
                Description = dto.Description,
                AssignedUserId = dto.AssignedUserId,
                ApproverId = dto.ApproverId,
                ApprovalType = approvalType,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
            return Ok(new { category.Id, category.Name });
        }

        // PUT: api/category/{id}
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] CreateCategoryDto dto)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null) return NotFound();

            var assignedUser = await _context.Users.FindAsync(dto.AssignedUserId);
            if (assignedUser == null)
                return BadRequest(new { message = "Assigned user not found" });

            if (dto.ApproverId.HasValue)
            {
                var approver = await _context.Users.FindAsync(dto.ApproverId.Value);
                if (approver == null)
                    return BadRequest(new { message = "Approver not found" });
            }

            if (!Enum.TryParse<ApprovalType>(dto.ApprovalType, out var approvalType))
                approvalType = ApprovalType.NoApproval;

            category.Name = dto.Name;
            category.Description = dto.Description;
            category.AssignedUserId = dto.AssignedUserId;
            category.ApproverId = dto.ApproverId;
            category.ApprovalType = approvalType;
            category.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();
            return Ok(new { category.Id, category.Name });
        }

        // DELETE: api/category/{id}
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null) return NotFound();

            var hasTickets = await _context.Tickets.AnyAsync(t => t.CategoryId == id);
            if (hasTickets)
                return BadRequest(new { message = "Cannot delete category with existing tickets. Deactivate it instead." });

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Category deleted" });
        }

        // ── Entity Assignments ────────────────────────────────────────────────

        // GET: api/category/{categoryId}/assignments
        [HttpGet("{categoryId}/assignments")]
        public async Task<IActionResult> GetAssignments(int categoryId)
        {
            var assignments = await _context.CategoryEntityAssignments
                .Where(a => a.CategoryId == categoryId)
                .Include(a => a.Entity)
                .Include(a => a.AssignedUser)
                .Include(a => a.Approver)
                .Select(a => new
                {
                    a.Id,
                    a.CategoryId,
                    a.EntityId,
                    EntityName = a.Entity != null ? a.Entity.Name : null,
                    a.AssignedUserId,
                    AssignedUserName = a.AssignedUser != null
                        ? $"{a.AssignedUser.FirstName} {a.AssignedUser.LastName}"
                        : null,
                    AssignedUserEmail = a.AssignedUser != null ? a.AssignedUser.Email : null,
                    a.ApproverId,
                    ApproverName = a.Approver != null
                        ? $"{a.Approver.FirstName} {a.Approver.LastName}"
                        : null,
                    a.IsActive,
                    a.AutoCloseAfterDays,
                    a.CreatedAt
                })
                .ToListAsync();

            return Ok(assignments);
        }

        // POST: api/category/{categoryId}/assignments
        [HttpPost("{categoryId}/assignments")]
        public async Task<IActionResult> CreateAssignment(int categoryId, [FromBody] CreateAssignmentDto dto)
        {
            var category = await _context.Categories.FindAsync(categoryId);
            if (category == null) return NotFound(new { message = "Category not found" });

            var entity = await _context.Entities.FindAsync(dto.EntityId);
            if (entity == null) return BadRequest(new { message = "Entity not found" });

            var technician = await _context.Users.FindAsync(dto.AssignedUserId);
            if (technician == null) return BadRequest(new { message = "Technician not found" });

            // Check for duplicate
            var existing = await _context.CategoryEntityAssignments
                .FirstOrDefaultAsync(a => a.CategoryId == categoryId && a.EntityId == dto.EntityId);
            if (existing != null)
                return BadRequest(new { message = "An assignment already exists for this category and entity. Update it instead." });

            var assignment = new CategoryEntityAssignment
            {
                CategoryId = categoryId,
                EntityId = dto.EntityId,
                AssignedUserId = dto.AssignedUserId,
                ApproverId = dto.ApproverId,
                IsActive = dto.IsActive,
                AutoCloseAfterDays = dto.AutoCloseAfterDays,
                CreatedAt = DateTime.UtcNow
            };

            _context.CategoryEntityAssignments.Add(assignment);
            await _context.SaveChangesAsync();
            return Ok(new { assignment.Id });
        }

        // PUT: api/category/assignments/{id}
        [HttpPut("assignments/{id}")]
        public async Task<IActionResult> UpdateAssignment(int id, [FromBody] CreateAssignmentDto dto)
        {
            var assignment = await _context.CategoryEntityAssignments.FindAsync(id);
            if (assignment == null) return NotFound();

            var technician = await _context.Users.FindAsync(dto.AssignedUserId);
            if (technician == null) return BadRequest(new { message = "Technician not found" });

            assignment.AssignedUserId = dto.AssignedUserId;
            assignment.ApproverId = dto.ApproverId;
            assignment.IsActive = dto.IsActive;
            assignment.AutoCloseAfterDays = dto.AutoCloseAfterDays;
            assignment.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return Ok(new { assignment.Id });
        }

        // DELETE: api/category/assignments/{id}
        [HttpDelete("assignments/{id}")]
        public async Task<IActionResult> DeleteAssignment(int id)
        {
            var assignment = await _context.CategoryEntityAssignments.FindAsync(id);
            if (assignment == null) return NotFound();

            _context.CategoryEntityAssignments.Remove(assignment);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Assignment removed" });
        }
    }

    public class CreateCategoryDto
    {
        public string Name { get; set; } = "";
        public string? Description { get; set; }
        public int AssignedUserId { get; set; }
        public int? ApproverId { get; set; }
        public string ApprovalType { get; set; } = "NoApproval";
        public bool IsActive { get; set; } = true;
    }

    public class CreateAssignmentDto
    {
        public int EntityId { get; set; }
        public int AssignedUserId { get; set; }
        public int? ApproverId { get; set; }
        public bool IsActive { get; set; } = true;
        public int AutoCloseAfterDays { get; set; } = 0;
    }
}
