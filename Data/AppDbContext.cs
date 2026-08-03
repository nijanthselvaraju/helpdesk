using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TicketingSystem.API;
using TicketingSystem.API.Models;

namespace TicketingSystem.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<Ticket> Tickets { get; set; }
        public DbSet<TicketComment> TicketComments { get; set; }
        public DbSet<TicketAttachment> TicketAttachments { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<CategoryEntityAssignment> CategoryEntityAssignments { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<Entity> Entities { get; set; }
        public DbSet<EntityType> EntityTypes { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ── User ──────────────────────────────────────────────────────────
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            // ── Category ──────────────────────────────────────────────────────
            modelBuilder.Entity<Category>()
                .HasOne(c => c.AssignedUser)
                .WithMany()
                .HasForeignKey(c => c.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Category>()
                .HasOne(c => c.Approver)
                .WithMany()
                .HasForeignKey(c => c.ApproverId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            // Store enum as string for readability in DB
            modelBuilder.Entity<Category>()
                .Property(c => c.ApprovalType)
                .HasConversion<string>();

            // ── CategoryEntityAssignment ───────────────────────────────────────
            modelBuilder.Entity<CategoryEntityAssignment>()
                .HasOne(a => a.Category)
                .WithMany(c => c.EntityAssignments)
                .HasForeignKey(a => a.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CategoryEntityAssignment>()
                .HasOne(a => a.Entity)
                .WithMany()
                .HasForeignKey(a => a.EntityId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CategoryEntityAssignment>()
                .HasOne(a => a.AssignedUser)
                .WithMany()
                .HasForeignKey(a => a.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CategoryEntityAssignment>()
                .HasOne(a => a.Approver)
                .WithMany()
                .HasForeignKey(a => a.ApproverId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            // One assignment per Category+Entity pair
            modelBuilder.Entity<CategoryEntityAssignment>()
                .HasIndex(a => new { a.CategoryId, a.EntityId })
                .IsUnique();

            // ── Ticket ────────────────────────────────────────────────────────
            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.Category)
                .WithMany()
                .HasForeignKey(t => t.CategoryId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.Entity)
                .WithMany()
                .HasForeignKey(t => t.EntityId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.CreatedBy)
                .WithMany(u => u.CreatedTickets)
                .HasForeignKey(t => t.CreatedByUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.AssignedTo)
                .WithMany()
                .HasForeignKey(t => t.AssignedToUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.Approver)
                .WithMany()
                .HasForeignKey(t => t.ApproverUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            modelBuilder.Entity<Ticket>()
                .HasOne(t => t.ApprovedBy)
                .WithMany()
                .HasForeignKey(t => t.ApprovedByUserId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            // ── TicketComment ─────────────────────────────────────────────────
            modelBuilder.Entity<TicketComment>()
                .HasOne(c => c.Ticket)
                .WithMany(t => t.Comments)
                .HasForeignKey(c => c.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TicketComment>()
                .HasOne(c => c.User)
                .WithMany()
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ── TicketAttachment ──────────────────────────────────────────────
            modelBuilder.Entity<TicketAttachment>()
                .HasOne(a => a.Ticket)
                .WithMany(t => t.Attachments)
                .HasForeignKey(a => a.TicketId)
                .OnDelete(DeleteBehavior.Cascade);

            // ── UserRole ──────────────────────────────────────────────────────
            modelBuilder.Entity<UserRole>()
                .HasKey(ur => ur.Id);

            modelBuilder.Entity<UserRole>()
                .HasOne(ur => ur.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(ur => ur.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserRole>()
                .HasOne(ur => ur.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(ur => ur.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            // ── RolePermission ────────────────────────────────────────────────
            modelBuilder.Entity<RolePermission>()
                .HasKey(rp => rp.Id);

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Role)
                .WithMany(r => r.RolePermissions)
                .HasForeignKey(rp => rp.RoleId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Permission)
                .WithMany(p => p.RolePermissions)
                .HasForeignKey(rp => rp.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            // ── Entity ────────────────────────────────────────────────────────
            modelBuilder.Entity<Entity>()
                .HasIndex(e => e.Name)
                .IsUnique();

            modelBuilder.Entity<EntityType>()
                .HasIndex(t => t.Name)
                .IsUnique();

            // ── Seed: Permissions ─────────────────────────────────────────────
            var permissions = new List<Permission>
            {
                new Permission { Id = 1,  Name = "CanCreateTicket",       Description = "User can create new tickets" },
                new Permission { Id = 2,  Name = "CanEditTicket",         Description = "User can edit tickets" },
                new Permission { Id = 3,  Name = "CanDeleteTicket",       Description = "User can delete tickets" },
                new Permission { Id = 4,  Name = "CanViewTicket",         Description = "User can view their own and assigned tickets" },
                new Permission { Id = 5,  Name = "CanAssignTicket",       Description = "User can assign tickets to technicians" },
                new Permission { Id = 6,  Name = "CanCommentTicket",      Description = "User can comment on tickets" },
                new Permission { Id = 7,  Name = "CanManageCategories",   Description = "User can create/edit categories" },
                new Permission { Id = 8,  Name = "CanManageUsers",        Description = "User can view/manage all users" },
                new Permission { Id = 9,  Name = "CanReopenTicket",       Description = "User can reopen closed tickets at any time" },
                new Permission { Id = 10, Name = "CanViewAllTickets",     Description = "User can view all tickets regardless of ownership" },
                new Permission { Id = 11, Name = "CanCloseTicket",        Description = "User can close tickets" },
                new Permission { Id = 12, Name = "CanApproveTicket",      Description = "User can approve or reject tickets in approval workflow" },
                new Permission { Id = 13, Name = "CanMarkTicketDone",     Description = "Technician can mark a ticket as resolved/done" },
            };
            modelBuilder.Entity<Permission>().HasData(permissions);

            // ── Seed: Roles ───────────────────────────────────────────────────
            var roles = new List<Role>
            {
                new Role { Id = 1, Name = "SuperAdmin",  Description = "Super Administrator with full access" },
                new Role { Id = 2, Name = "Admin",       Description = "Administrator" },
                new Role { Id = 3, Name = "User",        Description = "Regular User (Requester)" },
                new Role { Id = 4, Name = "Technician",  Description = "Support Technician" }
            };
            modelBuilder.Entity<Role>().HasData(roles);

            // ── Seed: RolePermissions ─────────────────────────────────────────
            var rolePermissions = new List<RolePermission>
            {
                // SuperAdmin — all permissions
                new RolePermission { Id = 1,  RoleId = 1, PermissionId = 1 },
                new RolePermission { Id = 2,  RoleId = 1, PermissionId = 2 },
                new RolePermission { Id = 3,  RoleId = 1, PermissionId = 3 },
                new RolePermission { Id = 4,  RoleId = 1, PermissionId = 4 },
                new RolePermission { Id = 9,  RoleId = 1, PermissionId = 5 },
                new RolePermission { Id = 10, RoleId = 1, PermissionId = 6 },
                new RolePermission { Id = 18, RoleId = 1, PermissionId = 7 },
                new RolePermission { Id = 19, RoleId = 1, PermissionId = 8 },
                new RolePermission { Id = 24, RoleId = 1, PermissionId = 9 },
                new RolePermission { Id = 26, RoleId = 1, PermissionId = 10 },
                new RolePermission { Id = 28, RoleId = 1, PermissionId = 11 },
                new RolePermission { Id = 31, RoleId = 1, PermissionId = 12 },
                new RolePermission { Id = 32, RoleId = 1, PermissionId = 13 },

                // Admin
                new RolePermission { Id = 5,  RoleId = 2, PermissionId = 1 },
                new RolePermission { Id = 6,  RoleId = 2, PermissionId = 2 },
                new RolePermission { Id = 7,  RoleId = 2, PermissionId = 4 },
                new RolePermission { Id = 11, RoleId = 2, PermissionId = 5 },
                new RolePermission { Id = 12, RoleId = 2, PermissionId = 6 },
                new RolePermission { Id = 20, RoleId = 2, PermissionId = 7 },
                new RolePermission { Id = 21, RoleId = 2, PermissionId = 8 },
                new RolePermission { Id = 25, RoleId = 2, PermissionId = 9 },
                new RolePermission { Id = 27, RoleId = 2, PermissionId = 10 },
                new RolePermission { Id = 29, RoleId = 2, PermissionId = 11 },
                new RolePermission { Id = 33, RoleId = 2, PermissionId = 12 },

                // User (Requester)
                new RolePermission { Id = 8,  RoleId = 3, PermissionId = 1 },
                new RolePermission { Id = 13, RoleId = 3, PermissionId = 4 },
                new RolePermission { Id = 14, RoleId = 3, PermissionId = 6 },

                // Technician
                new RolePermission { Id = 15, RoleId = 4, PermissionId = 4 },
                new RolePermission { Id = 16, RoleId = 4, PermissionId = 2 },
                new RolePermission { Id = 17, RoleId = 4, PermissionId = 6 },
                new RolePermission { Id = 22, RoleId = 4, PermissionId = 5 },
                new RolePermission { Id = 23, RoleId = 4, PermissionId = 1 },
                new RolePermission { Id = 30, RoleId = 4, PermissionId = 11 },
                new RolePermission { Id = 34, RoleId = 4, PermissionId = 13 },
            };
            modelBuilder.Entity<RolePermission>().HasData(rolePermissions);
        }
    }

    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            var connStr = "Server=localhost;Port=3306;Database=ticketing_db;User=ticketing_user;Password=NewPassword@123;";
            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionsBuilder.UseMySql(connStr, new MySqlServerVersion(new Version(9, 7, 1)));
            return new AppDbContext(optionsBuilder.Options);
        }
    }
}
