using Microsoft.EntityFrameworkCore;
using UserRequest.Models;

namespace UserRequest.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Request> Requests { get; set; }
        public DbSet<RequestHistory> RequestHistories { get; set; }
        public DbSet<Branch> Branches { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Branch>(entity =>
            {
                entity.ToTable("Branches");
                entity.HasKey(branch => branch.Id);
                entity.Property(branch => branch.Id).ValueGeneratedOnAdd();
                entity.Property(branch => branch.BranchCode).HasColumnName("BranchCode").IsRequired();
                entity.Property(branch => branch.BranchName).HasColumnName("BranchName").IsRequired();
                entity.Property(branch => branch.DistrictCode).HasColumnName("DistrictCode");
                entity.Property(branch => branch.DistrictName).HasColumnName("DistrictName");
            });

            // User Configuration
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.FirstName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.FathersName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.GFatherName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.Email).IsRequired().HasMaxLength(100);
                entity.HasIndex(e => e.Email).IsUnique();
                entity.Property(e => e.PasswordHash).IsRequired().HasMaxLength(255);
                entity.Property(e => e.PasswordResetTokenHash).HasMaxLength(64);
                entity.Property(e => e.PasswordResetTokenExpiresAt);
                entity.Property(e => e.EmployeeId).HasMaxLength(50);
                entity.Property(e => e.BranchCode).HasMaxLength(50);
                entity.Property(e => e.BranchName).HasMaxLength(100);
                entity.Property(e => e.DistrictCode).HasMaxLength(50);
                entity.Property(e => e.DistrictName).HasMaxLength(100);
                entity.Property(e => e.PhoneNumber).HasMaxLength(20);
                entity.Property(e => e.SystemRole)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(50);
                entity.Property(e => e.IsActive).IsRequired();
                entity.Property(e => e.CreatedAt).IsRequired();
                entity.Property(e => e.UpdatedAt).IsRequired(false);
            });

            // Request Configuration
            modelBuilder.Entity<Request>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.RequestNumber).IsRequired().HasMaxLength(50);
                entity.HasIndex(e => e.RequestNumber).IsUnique();
                entity.Property(e => e.FirstName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.FathersName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.GFatherName).IsRequired().HasMaxLength(50);
                entity.Property(e => e.BranchCode).HasMaxLength(50);
                entity.Property(e => e.BranchName).HasMaxLength(100);
                entity.Property(e => e.DistrictCode).HasMaxLength(50);
                entity.Property(e => e.EmployeeId).HasMaxLength(50);
                entity.Property(e => e.PhoneNumber).HasMaxLength(20);
                entity.Property(e => e.RequestTypes).IsRequired().HasMaxLength(255);
                entity.Property(e => e.AccessType)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(20);
                entity.Property(e => e.SystemType)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(20);
                entity.Property(e => e.RequestedRole)
                    .IsRequired()
                    .HasMaxLength(50);
                entity.Property(e => e.Status)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(20);
                entity.Property(e => e.CurrentLevel)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(50);
                entity.Property(e => e.StartDate).IsRequired(false);
                entity.Property(e => e.EndDate).IsRequired(false);
                entity.Property(e => e.CreatedAt).IsRequired();
                entity.Property(e => e.UpdatedAt).IsRequired(false);

                entity.HasOne(e => e.Requester)
                    .WithMany()
                    .HasForeignKey(e => e.RequesterId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(e => new { e.CurrentLevel, e.Status, e.BranchCode });
            });

            // RequestHistory Configuration
            modelBuilder.Entity<RequestHistory>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.RequestId).IsRequired();
                entity.Property(e => e.ActionBy).IsRequired();
                entity.Property(e => e.Action)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(20);
                entity.Property(e => e.ActionLevel)
                    .IsRequired()
                    .HasConversion<string>()
                    .HasMaxLength(50);
                entity.Property(e => e.Remarks).HasMaxLength(500);
                entity.Property(e => e.CreatedAt).IsRequired();

                entity.HasOne(e => e.Request)
                    .WithMany()
                    .HasForeignKey(e => e.RequestId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.ActionBy)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}