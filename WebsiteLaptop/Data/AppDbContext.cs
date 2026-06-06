using Microsoft.EntityFrameworkCore;
using WebsiteLaptop.Models;

namespace WebsiteLaptop.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Laptop> Laptops => Set<Laptop>();
    public DbSet<LaptopImage> LaptopImages => Set<LaptopImage>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<CompareList> CompareLists => Set<CompareList>();
    public DbSet<CompareListLaptop> CompareListLaptops => Set<CompareListLaptop>();
    public DbSet<ChatAISession> ChatAISessions => Set<ChatAISession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<Wishlist> Wishlists { get; set; }
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Category> Categories => Set<Category>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Laptop>().ToTable("Laptop");
        modelBuilder.Entity<User>().ToTable("User");
        modelBuilder.Entity<Order>().ToTable("Order");
        modelBuilder.Entity<Cart>().ToTable("Cart");
        modelBuilder.Entity<CartItem>().ToTable("CartItem");
        modelBuilder.Entity<OrderItem>().ToTable("OrderItem");
        modelBuilder.Entity<Review>().ToTable("Review");
        modelBuilder.Entity<LaptopImage>().ToTable("LaptopImage");
        modelBuilder.Entity<CompareList>().ToTable("CompareList");
        modelBuilder.Entity<CompareListLaptop>().ToTable("CompareListLaptop");
        modelBuilder.Entity<ChatAISession>().ToTable("ChatAISession");
        modelBuilder.Entity<ChatMessage>().ToTable("ChatMessage");
        modelBuilder.Entity<Brand>().ToTable("Brand");
        modelBuilder.Entity<Category>().ToTable("Category");

        modelBuilder.Entity<Laptop>()
            .HasOne(l => l.BrandInfo)
            .WithMany(b => b.Laptops)
            .HasForeignKey(l => l.BrandId);

        modelBuilder.Entity<Laptop>()
            .HasOne(l => l.CategoryInfo)
            .WithMany(c => c.Laptops)
            .HasForeignKey(l => l.CategoryId);
        modelBuilder.Entity<CompareListLaptop>()
            .HasKey(cl => new { cl.CompareId, cl.LaptopId });
        modelBuilder.Entity<Wishlist>()
            .HasIndex(w => new { w.UserId, w.LaptopId })
            .IsUnique();
    }
}