using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.API.Models;
using TicketingSystem.Data;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/role-permissions")]
    public class RolePermissionController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RolePermissionController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/role-permissions/matrix
        // Returns all roles, all permissions, and which combos are granted
        [HttpGet("matrix")]
        public async Task<IActionResult> GetMatrix()
        {
            var roles = await _context.Roles
                .Select(r => new { r.Id, r.Name, r.Description })
                .ToListAsync();

            var permissions = await _context.Permissions
                .Select(p => new { p.Id, p.Name, p.Description })
                .ToListAsync();

            var grants = await _context.RolePermissions
                .Select(rp => new { rp.RoleId, rp.PermissionId })
                .ToListAsync();

            return Ok(new { roles, permissions, grants });
        }

        // POST: api/role-permissions/toggle
        [HttpPost("toggle")]
        public async Task<IActionResult> Toggle([FromBody] TogglePermissionDto dto)
        {
            var role = await _context.Roles.FindAsync(dto.RoleId);
            if (role == null)
                return NotFound(new { message = "Role not found" });

            var permission = await _context.Permissions.FindAsync(dto.PermissionId);
            if (permission == null)
                return NotFound(new { message = "Permission not found" });

            var existing = await _context.RolePermissions
                .FirstOrDefaultAsync(rp => rp.RoleId == dto.RoleId && rp.PermissionId == dto.PermissionId);

            if (existing != null)
            {
                // Revoke
                _context.RolePermissions.Remove(existing);
                await _context.SaveChangesAsync();
                return Ok(new { granted = false });
            }
            else
            {
                // Grant
                _context.RolePermissions.Add(new RolePermission
                {
                    RoleId = dto.RoleId,
                    PermissionId = dto.PermissionId
                });
                await _context.SaveChangesAsync();
                return Ok(new { granted = true });
            }
        }
    }

    public class TogglePermissionDto
    {
        public int RoleId { get; set; }
        public int PermissionId { get; set; }
    }
}
