using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WebsiteLaptop.Models;

public class User
{
    [Key]
    public int UserId { get; set; }

    [Required]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }

    [Required]
    public string Role { get; set; } = "user";

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public Cart? Cart { get; set; }
    public ICollection<Order> Orders { get; set; } = new List<Order>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<CompareList> CompareLists { get; set; } = new List<CompareList>();
    public ICollection<ChatAISession> ChatAISessions { get; set; } = new List<ChatAISession>();
    public ICollection<Wishlist> Wishlists { get; set; } = new List<Wishlist>();
}

public class Brand
{
    [Key]
    public int BrandId { get; set; }

    [Required]
    public string Name { get; set; } = "";

    public ICollection<Laptop> Laptops { get; set; } = new List<Laptop>();
}

public class Category
{
    [Key]
    public int CategoryId { get; set; }

    [Required]
    public string Name { get; set; } = "";

    public ICollection<Laptop> Laptops { get; set; } = new List<Laptop>();
}

public class Laptop
{
    [Key]
    public int LaptopId { get; set; }

    [Required]
    public string Name { get; set; } = "";

    public int? BrandId { get; set; }

    public int? CategoryId { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    public string? Cpu { get; set; }
    public string? Ram { get; set; }
    public string? Storage { get; set; }
    public string? Gpu { get; set; }
    public string? Screen { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? Weight { get; set; }

    public string? Description { get; set; }
    public int Stock { get; set; }
    public bool IsSelling { get; set; }
    public string? Battery { get; set; }

    [ForeignKey("BrandId")]
    public Brand? BrandInfo { get; set; }

    [ForeignKey("CategoryId")]
    public Category? CategoryInfo { get; set; }

    public ICollection<LaptopImage> Images { get; set; } = new List<LaptopImage>();
    public ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
    public ICollection<CompareListLaptop> CompareListLaptops { get; set; } = new List<CompareListLaptop>();
    public ICollection<Wishlist> Wishlists { get; set; } = new List<Wishlist>();
}

public class LaptopImage
{
    [Key]
    public int ImageId { get; set; }

    public int LaptopId { get; set; }

    [Required]
    public string url { get; set; } = "";

    public bool IsPrimary { get; set; } = false;


    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }
}

public class Cart
{
    [Key]
    public int CartId { get; set; }

    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [ForeignKey("UserId")]
    public User? User { get; set; }
    public ICollection<CartItem> CartItems { get; set; } = new List<CartItem>();
}

public class CartItem
{
    [Key]
    public int CartItemId { get; set; }

    public int CartId { get; set; }
    public int LaptopId { get; set; }
    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }

    public DateTime AddedAt { get; set; } = DateTime.Now;


    [ForeignKey("CartId")]
    public Cart? Cart { get; set; }

    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }
}

public class Order
{
    [Key]
    public int OrderId { get; set; }

    public int UserId { get; set; }
    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }
    public string? RecipientAddress { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal ShippingFee { get; set; } = 0;


    public string Status { get; set; } = "Cho xac nhan";
    public string? PaymentMethod { get; set; } = "cod"; 
    public string? PaymentStatus { get; set; } = "unpaid"; 
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;


    [ForeignKey("UserId")]
    public User? User { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}

public class OrderItem
{
    [Key]
    public int OrderItemId { get; set; }

    public int OrderId { get; set; }
    public int LaptopId { get; set; }
    public int Quantity { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal UnitPrice { get; set; }


    [ForeignKey("OrderId")]
    public Order? Order { get; set; }

    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }
}

public class Review
{
    [Key]
    public int ReviewId { get; set; }

    public int LaptopId { get; set; }
    public int UserId { get; set; }

    [Range(1, 5)]
    public byte Rating { get; set; }

    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }

    [ForeignKey("UserId")]
    public User? User { get; set; }
}

public class CompareList
{
    [Key]
    public int CompareId { get; set; }

    public int UserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.Now;


    [ForeignKey("UserId")]
    public User? User { get; set; }
    public ICollection<CompareListLaptop> CompareListLaptops { get; set; } = new List<CompareListLaptop>();
}

public class CompareListLaptop
{
    public int CompareId { get; set; }
    public int LaptopId { get; set; }


    [ForeignKey("CompareId")]
    public CompareList? CompareList { get; set; }

    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }
}

public class ChatAISession
{
    [Key]
    public int SessionId { get; set; }

    public int UserId { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.Now;

    [ForeignKey("UserId")]
    public User? User { get; set; }
    public ICollection<ChatMessage> ChatMessages { get; set; } = new List<ChatMessage>();
}

public class ChatMessage
{
    [Key]
    public int MessageId { get; set; }

    public int SessionId { get; set; }
    public string Content { get; set; } = "";
    public string Sender { get; set; } = "user"; 
    public DateTime Timestamp { get; set; } = DateTime.Now;

    [ForeignKey("SessionId")]
    public ChatAISession? ChatAISession { get; set; }
}

public class Wishlist
{
    [Key]
    public int WishlistId { get; set; }

    public int UserId { get; set; }

    public int LaptopId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [ForeignKey("UserId")]
    public User? User { get; set; }

    [ForeignKey("LaptopId")]
    public Laptop? Laptop { get; set; }
}
