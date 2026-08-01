using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicketingSystem.Data;
using ClosedXML.Excel;

namespace TicketingSystem.API.Controllers
{
    [ApiController]
    [Route("api/users")]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/users
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var users = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.Entity)
                .Select(u => new
                {
                    u.Id,
                    u.EmployeeCode,
                    u.Username,
                    u.FirstName,
                    u.LastName,
                    u.Email,
                    u.PhoneNumber,
                    u.IsActive,
                    u.LastLogin,
                    u.EntityId,
                    EntityName = u.Entity != null ? u.Entity.Name : null,
                    Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList()
                })
                .ToListAsync();

            return Ok(users);
        }

        // GET: api/users/technicians
        [HttpGet("technicians")]
        public async Task<IActionResult> GetTechnicians()
        {
            var technicians = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Where(u => u.IsActive && u.UserRoles.Any(ur =>
                    ur.Role.Name == "Technician" ||
                    ur.Role.Name == "Admin" ||
                    ur.Role.Name == "SuperAdmin"))
                .Select(u => new { u.Id, u.FirstName, u.LastName, u.Email })
                .ToListAsync();

            return Ok(technicians);
        }

        // GET: api/users/5
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var user = await _context.Users
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Include(u => u.Entity)
                .Where(u => u.Id == id)
                .Select(u => new
                {
                    u.Id,
                    u.EmployeeCode,
                    u.Username,
                    u.FirstName,
                    u.LastName,
                    u.Email,
                    u.PhoneNumber,
                    u.IsActive,
                    u.EntityId,
                    EntityName = u.Entity != null ? u.Entity.Name : null,
                    RoleId = u.UserRoles.Select(ur => ur.RoleId).FirstOrDefault(),
                    Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList()
                })
                .FirstOrDefaultAsync();

            if (user == null) return NotFound();
            return Ok(user);
        }

        // POST: api/users
        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email) || string.IsNullOrWhiteSpace(dto.Password))
                return BadRequest(new { message = "Email and password are required" });

            if (dto.Password.Length < 8)
                return BadRequest(new { message = "Password must be at least 8 characters" });

            if (await _context.Users.AnyAsync(u => u.Email == dto.Email))
                return BadRequest(new { message = "Email already exists" });

            if (!string.IsNullOrWhiteSpace(dto.Username) &&
                await _context.Users.AnyAsync(u => u.Username == dto.Username.Trim()))
                return BadRequest(new { message = "Username already exists" });

            if (!string.IsNullOrWhiteSpace(dto.EmployeeCode) &&
                await _context.Users.AnyAsync(u => u.EmployeeCode == dto.EmployeeCode.Trim()))
                return BadRequest(new { message = "Employee code already exists" });

            var role = await _context.Roles.FindAsync(dto.RoleId);
            if (role == null) return BadRequest(new { message = "Invalid role" });

            var user = new Models.User
            {
                EmployeeCode = dto.EmployeeCode?.Trim() ?? "",
                Username = dto.Username?.Trim() ?? "",
                Email = dto.Email.Trim(),
                FirstName = dto.FirstName?.Trim() ?? "",
                LastName = dto.LastName?.Trim() ?? "",
                PhoneNumber = dto.PhoneNumber?.Trim(),
                EntityId = dto.EntityId,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            _context.UserRoles.Add(new Models.UserRole { UserId = user.Id, RoleId = dto.RoleId });
            await _context.SaveChangesAsync();

            return Ok(new { message = "User created successfully", userId = user.Id });
        }

        // PUT: api/users/5
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto dto)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(dto.Email) && dto.Email != user.Email)
            {
                if (await _context.Users.AnyAsync(u => u.Email == dto.Email && u.Id != id))
                    return BadRequest(new { message = "Email already in use" });
                user.Email = dto.Email.Trim();
            }

            if (!string.IsNullOrWhiteSpace(dto.Username) && dto.Username != user.Username)
            {
                if (await _context.Users.AnyAsync(u => u.Username == dto.Username.Trim() && u.Id != id))
                    return BadRequest(new { message = "Username already in use" });
                user.Username = dto.Username.Trim();
            }

            if (!string.IsNullOrWhiteSpace(dto.EmployeeCode) && dto.EmployeeCode != user.EmployeeCode)
            {
                if (await _context.Users.AnyAsync(u => u.EmployeeCode == dto.EmployeeCode.Trim() && u.Id != id))
                    return BadRequest(new { message = "Employee code already in use" });
                user.EmployeeCode = dto.EmployeeCode.Trim();
            }

            user.FirstName = dto.FirstName?.Trim() ?? user.FirstName;
            user.LastName = dto.LastName?.Trim() ?? user.LastName;
            user.PhoneNumber = dto.PhoneNumber?.Trim();
            user.EntityId = dto.EntityId;

            if (!string.IsNullOrWhiteSpace(dto.NewPassword))
            {
                if (dto.NewPassword.Length < 8)
                    return BadRequest(new { message = "Password must be at least 8 characters" });
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "User updated successfully" });
        }

        // PATCH: api/users/5/role
        [HttpPatch("{id}/role")]
        public async Task<IActionResult> UpdateRole(int id, [FromBody] UpdateRoleDto dto)
        {
            var user = await _context.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id);
            if (user == null) return NotFound();

            var role = await _context.Roles.FindAsync(dto.RoleId);
            if (role == null) return BadRequest(new { message = "Role not found" });

            _context.UserRoles.RemoveRange(user.UserRoles);
            _context.UserRoles.Add(new Models.UserRole { UserId = id, RoleId = dto.RoleId });
            await _context.SaveChangesAsync();

            return Ok(new { message = $"Role updated to {role.Name}" });
        }

        // PATCH: api/users/5/status
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusDto dto)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound();

            user.IsActive = dto.IsActive;
            await _context.SaveChangesAsync();

            return Ok(new { message = dto.IsActive ? "User activated" : "User deactivated" });
        }

        // PATCH: api/users/5/fcm-token
        [HttpPatch("{id}/fcm-token")]
        public async Task<IActionResult> UpdateFcmToken(int id, [FromBody] UpdateFcmTokenDto dto)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound();

            user.FcmToken = dto.FcmToken;
            await _context.SaveChangesAsync();

            return Ok(new { message = "FCM token updated" });
        }

        // POST: api/users/parse-xlsx
        [HttpPost("parse-xlsx")]
        public async Task<IActionResult> ParseXlsx(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file provided" });

            try
            {
                using var stream = file.OpenReadStream();
                using var wb = new XLWorkbook(stream);
                var ws = wb.Worksheets.First();

                // Read header row — normalize: lowercase, remove spaces
                var headerRow = ws.Row(1);
                var headers = new Dictionary<string, int>();
                for (int c = 1; c <= headerRow.LastCellUsed()?.Address.ColumnNumber; c++)
                {
                    var key = headerRow.Cell(c).GetString().Trim().ToLower().Replace(" ", "");
                    if (!string.IsNullOrEmpty(key)) headers[key] = c;
                }

                int Col(params string[] names)
                {
                    foreach (var n in names)
                    {
                        var key = n.ToLower().Replace(" ", "");
                        if (headers.TryGetValue(key, out var col)) return col;
                    }
                    return -1;
                }

                int cEmpCode = Col("employeecode", "employecode", "empcode");
                int cName = Col("employeename", "employname", "name");
                int cFirst = Col("firstname");
                int cLast = Col("lastname");
                int cEmail = Col("email");
                int cPhone = Col("phone", "phonenumber");
                int cUsername = Col("username");
                int cEntity = Col("entityname", "entity");
                int cRole = Col("role");
                int cPass = Col("password");

                var rows = new List<object>();
                int lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

                for (int r = 2; r <= lastRow; r++)
                {
                    var row = ws.Row(r);
                    string Get(int col) => col > 0 ? row.Cell(col).GetString().Trim() : "";

                    if (string.IsNullOrWhiteSpace(Get(cEmail)) && string.IsNullOrWhiteSpace(Get(cName)) && string.IsNullOrWhiteSpace(Get(cFirst)))
                        continue; // skip empty rows

                    rows.Add(new
                    {
                        EmployeeCode = Get(cEmpCode),
                        EmployeeName = Get(cName),
                        FirstName = Get(cFirst),
                        LastName = Get(cLast),
                        Email = Get(cEmail),
                        Phone = Get(cPhone),
                        Username = Get(cUsername),
                        EntityName = Get(cEntity),
                        Role = Get(cRole),
                        Password = Get(cPass)
                    });
                }

                return Ok(rows);
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Failed to parse XLSX: " + ex.Message });
            }
        }

        // DELETE: api/users/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound(new { message = "User not found" });

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "User deleted successfully" });
        }
    }

    public class UpdateRoleDto { public int RoleId { get; set; } }
    public class UpdateStatusDto { public bool IsActive { get; set; } }

    public class CreateUserDto
    {
        public string EmployeeCode { get; set; } = "";
        public string Username { get; set; } = "";
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string? PhoneNumber { get; set; }
        public int? EntityId { get; set; }
        public int RoleId { get; set; }
    }

    public class UpdateUserDto
    {
        public string? EmployeeCode { get; set; }
        public string? Username { get; set; }
        public string? Email { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? PhoneNumber { get; set; }
        public int? EntityId { get; set; }
        public string? NewPassword { get; set; }
    }

    public class UpdateFcmTokenDto { public string? FcmToken { get; set; } }
}
