using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace WebsiteLaptop.ViewModels;

public class CartItemVM
{
    public int LaptopId { get; set; }
    public string Name { get; set; } = "";
    public string? Image { get; set; }
    public decimal Price { get; set; }
    public int Quantity { get; set; }

    [JsonIgnore]
    public decimal Subtotal => Price * Quantity;
}

public class CheckoutVM
{
    public string RecipientName { get; set; } = "";
    public string RecipientPhone { get; set; } = "";
    public string RecipientAddress { get; set; } = "";
    public string? Note { get; set; }
    public string PaymentMethod { get; set; } = "cod";

    public List<CartItemVM> Items { get; set; } = new();

    public decimal Total => Items.Sum(i => i.Subtotal);
}

public class laptopFilterVM
{
    public string? Q { get; set; }
    public string? Brand { get; set; }
    public string? Category { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Ram { get; set; }

    public string? Cpu { get; set; }
    public string? Gpu { get; set; }
    public string? Storage { get; set; }
    public string? Battery { get; set; }

    public string Sort { get; set; } = "newest";
    public int Page { get; set; } = 1;
}
public class ContactVM
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Subject { get; set; } = "";
    public string Message { get; set; } = "";
}



public class ProfileVM
{
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập họ và tên")]
    public string FullName { get; set; } = "";

    public string? Phone { get; set; }

    public string? Address { get; set; }
}



public class AiChatRequestVM
{
    [Required(ErrorMessage = "Vui lòng nhập nội dung cần tư vấn")]
    public string Message { get; set; } = "";

    public List<ChatMsg> History { get; set; } = new();
}

public class ChatMsg
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = "";
}

public class AiChatResponseVM
{
    public string Reply { get; set; } = "";
    public string Need { get; set; } = "general";
    public decimal? Budget { get; set; }

    public List<LaptopSuggestionVM> Suggestions { get; set; } = new();
}

public class LaptopSuggestionVM
{
    public int LaptopId { get; set; }

    public string Name { get; set; } = "";

    public string Brand { get; set; } = "";

    public string? Image { get; set; }

    public decimal Price { get; set; }

    public double Score { get; set; }

    public string Reason { get; set; } = "";
}

public class AiLaptopIntentVM
{
    public string IntentType { get; set; } = "laptop_need";

    public string Need { get; set; } = "general";

    public decimal? MinBudget { get; set; }

    public decimal? Budget { get; set; }

    public string? Brand { get; set; }

    public List<string> Priorities { get; set; } = new();

    public string? Reply { get; set; }
}




public class AdminLaptopVM
{
    public int LaptopId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên laptop")]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn hãng laptop")]
    public int? BrandId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn danh mục laptop")]
    public int? CategoryId { get; set; }

    [Range(0, double.MaxValue, ErrorMessage = "Giá bán không hợp lệ")]
    public decimal Price { get; set; }

    public string? Cpu { get; set; }

    public string? Ram { get; set; }

    public string? Storage { get; set; }

    public string? Gpu { get; set; }

    public string? Screen { get; set; }

    public decimal? Weight { get; set; }

    public string? Description { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Tồn kho không hợp lệ")]
    public int Stock { get; set; }

    public bool IsSelling { get; set; } = true;

    public string? PrimaryImageUrl { get; set; }
    public IFormFile? PrimaryImageFile { get; set; }
    public string? Battery { get; set; }
}

public class AdminRevenueVM
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    public decimal TotalRevenue { get; set; }
    public int CompletedOrderCount { get; set; }
    public int SoldProductCount { get; set; }
    public decimal AverageOrderValue { get; set; }

    public List<AdminTopProductRevenueVM> TopProducts { get; set; } = new();
}

public class AdminTopProductRevenueVM
{
    public int LaptopId { get; set; }
    public string LaptopName { get; set; } = "";
    public int SoldQuantity { get; set; }
    public decimal Revenue { get; set; }
}


public class ZaloPayCallbackRequest
{
    public string Data { get; set; } = "";
    public string Mac { get; set; } = "";
    public int Type { get; set; }
}

public class ZaloPayCallbackData
{
    [JsonPropertyName("app_id")]
    public int AppId { get; set; }

    [JsonPropertyName("app_trans_id")]
    public string AppTransId { get; set; } = "";

    [JsonPropertyName("app_time")]
    public long AppTime { get; set; }

    [JsonPropertyName("app_user")]
    public string AppUser { get; set; } = "";

    [JsonPropertyName("amount")]
    public long Amount { get; set; }

    [JsonPropertyName("embed_data")]
    public string EmbedData { get; set; } = "";

    [JsonPropertyName("item")]
    public string Item { get; set; } = "";

    [JsonPropertyName("zp_trans_id")]
    public long ZpTransId { get; set; }

    [JsonPropertyName("server_time")]
    public long ServerTime { get; set; }

    [JsonPropertyName("channel")]
    public int Channel { get; set; }

    [JsonPropertyName("merchant_user_id")]
    public string MerchantUserId { get; set; } = "";
}