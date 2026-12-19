using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WMBank.Api.Models;

namespace WMBank.Api.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();
    public DbSet<BankingProduct> Products => Set<BankingProduct>();
    public DbSet<BankingApplication> Applications => Set<BankingApplication>();
    public DbSet<KycDocument> Documents => Set<KycDocument>();
    public DbSet<ApplicationStatusHistory> StatusHistory => Set<ApplicationStatusHistory>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<SupportTicket> Tickets => Set<SupportTicket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<AiAnalysisRecord> Analyses => Set<AiAnalysisRecord>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        var tickets = builder.Entity<SupportTicket>();
        tickets.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.CustomerId).OnDelete(DeleteBehavior.Restrict);
        tickets.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.AssignedAgentId).OnDelete(DeleteBehavior.Restrict);
        tickets.HasOne<BankingApplication>().WithMany().HasForeignKey(t => t.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        tickets.HasMany(t => t.Messages).WithOne().HasForeignKey(m => m.TicketId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<TicketMessage>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(m => m.SenderUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiAnalysisRecord>().HasOne<SupportTicket>().WithMany()
            .HasForeignKey(r => r.TicketId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<AiAnalysisRecord>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(r => r.AgentId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<CustomerProfile>().HasOne(p => p.User).WithOne()
            .HasForeignKey<CustomerProfile>(p => p.UserId);

        builder.Entity<BankingProduct>().HasData(
            new BankingProduct { Id = 1, ProductType = ProductType.Savings, Name = "Savings Account",
                Description = "Apply for a personal savings account." },
            new BankingProduct { Id = 2, ProductType = ProductType.Card, Name = "Credit Card",
                Description = "Apply for a credit card and request a credit limit." },
            new BankingProduct { Id = 3, ProductType = ProductType.Loan, Name = "Personal Loan",
                Description = "Choose your loan amount and repayment term." });

        var applications = builder.Entity<BankingApplication>();
        applications.HasOne(a => a.Customer).WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.Restrict);
        applications.HasOne(a => a.Product).WithMany().HasForeignKey(a => a.ProductId).OnDelete(DeleteBehavior.Restrict);
        applications.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ReviewingOfficerId).OnDelete(DeleteBehavior.Restrict);
        applications.HasMany(a => a.Documents).WithOne().HasForeignKey(d => d.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        applications.HasMany(a => a.History).WithOne().HasForeignKey(h => h.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<ApplicationStatusHistory>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(h => h.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<KycDocument>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(d => d.VerifiedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Notification>().HasOne<ApplicationUser>().WithMany()
            .HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Notification>().HasOne<BankingApplication>().WithMany()
            .HasForeignKey(n => n.RelatedApplicationId).OnDelete(DeleteBehavior.Restrict);
    }
}
