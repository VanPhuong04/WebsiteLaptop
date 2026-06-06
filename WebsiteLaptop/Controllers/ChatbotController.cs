using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.Services;
using WebsiteLaptop.ViewModels;


namespace WebsiteLaptop.Controllers;

public class ChatbotController : Controller
{
    private readonly AppDbContext _context;
    private readonly GeminiIntentService _geminiIntentService;

    public ChatbotController(AppDbContext context, GeminiIntentService geminiIntentService)
    {
        _context = context;
        _geminiIntentService = geminiIntentService;
    }

    [HttpGet]
    public async Task<IActionResult> Test(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return Json(new
            {
                success = false,
                message = "Vui lòng nhập nội dung cần test. Ví dụ: /Chatbot/Test?message=Em cần laptop học lập trình khoảng 20 triệu"
            });
        }

        var intent = await _geminiIntentService.AnalyzeLaptopNeedAsync(message);

        var suggestions = intent.IntentType == "laptop_need"
            ? await GetLaptopSuggestionsAsync(intent)
            : new List<LaptopSuggestionVM>();

        return Json(new
        {
            success = true,
            originalMessage = message,
            intent,
            suggestions
        });
    }

    [HttpPost]
    public async Task<IActionResult> Ask([FromBody] AiChatRequestVM request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Message))
        {
            return Json(new AiChatResponseVM
            {
                Reply = "Bạn hãy nhập nhu cầu mua laptop để mình tư vấn nhé.",
                Need = "empty",
                Budget = null,
                Suggestions = new List<LaptopSuggestionVM>()
            });
        }

        var userMessage = request.Message.Trim();

        var intent = await _geminiIntentService.AnalyzeLaptopNeedAsync(userMessage);

        if (intent.IntentType != "laptop_need")
        {
            return Json(new AiChatResponseVM
            {
                Reply = string.IsNullOrWhiteSpace(intent.Reply)
                    ? BuildDefaultReply(intent.IntentType)
                    : intent.Reply,
                Need = intent.IntentType,
                Budget = null,
                Suggestions = new List<LaptopSuggestionVM>()
            });
        }

        var suggestions = await GetLaptopSuggestionsAsync(intent);
        var reply = BuildReply(intent, suggestions);

        return Json(new AiChatResponseVM
        {
            Reply = reply,
            Need = intent.Need,
            Budget = intent.Budget,
            Suggestions = suggestions
        });
    }

    private async Task<List<LaptopSuggestionVM>> GetLaptopSuggestionsAsync(AiLaptopIntentVM intent)
    {
        var query = _context.Laptops
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .Where(l => l.IsSelling && l.Stock > 0)
            .AsQueryable();

        var allCandidates = await query.ToListAsync();

        if (!string.IsNullOrWhiteSpace(intent.Brand))
        {
            var brandCandidates = allCandidates
                 .Where(l => string.Equals(
                     NormalizeBrand(GetBrandName(l)),
                     NormalizeBrand(intent.Brand),
                     StringComparison.OrdinalIgnoreCase))
                 .ToList();

            if (brandCandidates.Any())
            {
                allCandidates = brandCandidates;
            }
        }

        if (!allCandidates.Any())
        {
            return new List<LaptopSuggestionVM>();
        }

        var candidates = allCandidates;

        if (intent.MinBudget.HasValue || intent.Budget.HasValue)
        {
            var minPrice = intent.MinBudget ?? 0;
            var maxPrice = intent.Budget.HasValue
                ? intent.Budget.Value * 1.05m
                : decimal.MaxValue;

            var budgetCandidates = candidates
                .Where(l => l.Price >= minPrice && l.Price <= maxPrice)
                .ToList();

            if (budgetCandidates.Any())
            {
                candidates = budgetCandidates;
            }
            else
            {
                return new List<LaptopSuggestionVM>();
            }
        }


        var categoryCandidates = candidates
            .Where(l => CategoryMatchesNeed(GetCategoryName(l), intent.Need))
            .ToList();

        if (categoryCandidates.Any())
        {
            candidates = categoryCandidates;
        }

        var suggestions = candidates
            .Select(laptop => new LaptopSuggestionVM
            {
                LaptopId = laptop.LaptopId,
                Name = laptop.Name,
                Brand = GetBrandName(laptop),
                Image = GetImage(laptop),
                Price = laptop.Price,
                Score = CalculateScore(laptop, intent),
                Reason = BuildReason(laptop, intent)
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Price)
            .Take(5)
            .ToList();

        return suggestions;
    }

    private static string BuildReply(AiLaptopIntentVM intent, List<LaptopSuggestionVM> suggestions)
    {
        if (!suggestions.Any())
        {
            return "Mình chưa tìm thấy laptop phù hợp trong dữ liệu hiện tại. Bạn có thể thử nhập lại nhu cầu hoặc tăng ngân sách một chút.";
        }

        var needText = NeedText(intent.Need);

        if (intent.MinBudget.HasValue && intent.Budget.HasValue)
        {
            return $"Mình đã phân tích nhu cầu của bạn là {needText}, ngân sách từ {intent.MinBudget.Value:N0}đ đến {intent.Budget.Value:N0}đ. Dưới đây là một số laptop phù hợp nhất trong hệ thống.";
        }

        if (intent.MinBudget.HasValue)
        {
            return $"Mình đã phân tích nhu cầu của bạn là {needText}, ngân sách từ {intent.MinBudget.Value:N0}đ trở lên. Dưới đây là một số laptop phù hợp nhất trong hệ thống.";
        }

        if (intent.Budget.HasValue)
        {
            return $"Mình đã phân tích nhu cầu của bạn là {needText}, ngân sách khoảng {intent.Budget.Value:N0}đ. Dưới đây là một số laptop phù hợp nhất trong hệ thống.";
        }

        return $"Mình đã phân tích nhu cầu của bạn là {needText}. Dưới đây là một số laptop phù hợp nhất trong hệ thống.";
    }

    private static string BuildDefaultReply(string? intentType)
    {
        return intentType switch
        {
            "smalltalk" =>
                "Xin chào! Mình là trợ lý AI tư vấn laptop. Bạn hãy cho mình biết nhu cầu sử dụng, ngân sách hoặc hãng yêu thích để mình gợi ý sản phẩm phù hợp nhé.",

            "out_of_scope" =>
                "Mình chỉ hỗ trợ tư vấn chọn laptop theo nhu cầu, ngân sách, hãng và cấu hình. Bạn có thể hỏi mình về laptop học tập, văn phòng, gaming hoặc đồ họa nhé.",

            "nonsense" =>
                "Mình chưa hiểu rõ nội dung bạn nhập. Bạn có thể nhập nhu cầu mua laptop cụ thể hơn, ví dụ: “Em cần laptop học lập trình khoảng 20 triệu”.",

            _ =>
                "Bạn hãy nhập nhu cầu mua laptop để mình tư vấn nhé."
        };
    }

    private static string NeedText(string? need)
    {
        return need switch
        {
            "programming" => "học lập trình / làm phần mềm",
            "gaming" => "chơi game",
            "office" => "học tập / văn phòng",
            "graphic" => "thiết kế đồ họa / dựng video",
            _ => "sử dụng thông thường"
        };
    }

    private static string GetImage(Laptop laptop)
    {
        var imageName = laptop.Images?.FirstOrDefault(x => x.IsPrimary)?.url
                        ?? laptop.Images?.FirstOrDefault()?.url;

        if (string.IsNullOrWhiteSpace(imageName))
        {
            return "/images/laptops/no_img.jpg";
        }

        return imageName.StartsWith("/") || imageName.StartsWith("http")
            ? imageName
            : "/images/laptops/" + imageName;
    }

    private static double CalculateScore(Laptop laptop, AiLaptopIntentVM intent)
    {
        double cpu = CpuScore(laptop.Cpu);
        double ram = RamScore(laptop.Ram);
        double storage = StorageScore(laptop.Storage);
        double gpu = GpuScore(laptop.Gpu);
        double screen = ScreenScore(laptop.Screen);
        double weight = WeightScore(laptop.Weight);
        double battery = BatteryScore(laptop.Battery);
        double price = PriceScore(laptop.Price, intent.Budget, intent.MinBudget);

        double score = intent.Need switch
        {
            "programming" =>
                cpu * 0.35 +
                ram * 0.30 +
                storage * 0.20 +
                price * 0.15,

            "gaming" =>
                gpu * 0.45 +
                cpu * 0.25 +
                ram * 0.15 +
                screen * 0.10 +
                price * 0.05,

            "graphic" =>
                gpu * 0.30 +
                screen * 0.25 +
                ram * 0.20 +
                cpu * 0.15 +
                storage * 0.10,

            "office" =>
                price * 0.25 +
                weight * 0.20 +
                battery * 0.20 +
                screen * 0.15 +
                ram * 0.10 +
                cpu * 0.10,

            _ =>
                cpu * 0.20 +
                ram * 0.20 +
                storage * 0.15 +
                gpu * 0.15 +
                screen * 0.15 +
                price * 0.15
        };

        foreach (var priority in intent.Priorities)
        {
            score += priority switch
            {
                "cpu" => cpu * 0.03,
                "ram" => ram * 0.03,
                "ssd" => storage * 0.03,
                "gpu" => gpu * 0.03,
                "screen" => screen * 0.03,
                "weight" => weight * 0.03,
                "battery" => battery * 0.03,
                "price" => price * 0.03,
                _ => 0
            };
        }

        if (intent.Budget.HasValue && laptop.Price > intent.Budget.Value)
        {
            score -= 8;
        }

        score = Math.Clamp(score, 0, 100);

        return Math.Round(score, 1);
    }

    private static string BuildReason(Laptop laptop, AiLaptopIntentVM intent)
    {
        var parts = new List<string>();

        if (intent.Need == "programming")
        {
            parts.Add($"phù hợp học lập trình nhờ CPU {Text(laptop.Cpu)}, RAM {Text(laptop.Ram)} và ổ cứng {Text(laptop.Storage)}");
        }
        else if (intent.Need == "gaming")
        {
            parts.Add($"phù hợp chơi game nhờ GPU {Text(laptop.Gpu)}, CPU {Text(laptop.Cpu)} và RAM {Text(laptop.Ram)}");
        }
        else if (intent.Need == "graphic")
        {
            parts.Add($"phù hợp thiết kế đồ họa nhờ GPU {Text(laptop.Gpu)}, màn hình {Text(laptop.Screen)} và RAM {Text(laptop.Ram)}");
        }
        else if (intent.Need == "office")
        {
            parts.Add($"phù hợp học tập/văn phòng nhờ cấu hình ổn, giá {laptop.Price:N0}đ và trọng lượng {WeightText(laptop.Weight)}");
        }
        else
        {
            parts.Add($"có cấu hình cân bằng với CPU {Text(laptop.Cpu)}, RAM {Text(laptop.Ram)} và giá {laptop.Price:N0}đ");
        }

        if (intent.Budget.HasValue)
        {
            if (laptop.Price <= intent.Budget.Value)
            {
                parts.Add("nằm trong ngân sách bạn đưa ra");
            }
            else
            {
                parts.Add("cao hơn ngân sách một chút nhưng có cấu hình đáng cân nhắc");
            }
        }

        return string.Join(", ", parts) + ".";
    }

    private static string Text(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? "đang cập nhật" : value;
    }

    private static string WeightText(decimal? weight)
    {
        return weight.HasValue ? $"{weight.Value:N2} kg" : "đang cập nhật";
    }

    private static double CpuScore(string? cpu)
    {
        if (string.IsNullOrWhiteSpace(cpu))
        {
            return 50;
        }

        cpu = cpu.ToLower();

        if (cpu.Contains("i9") || cpu.Contains("ryzen 9") || cpu.Contains("ultra 9") || cpu.Contains("m3 max"))
        {
            return 100;
        }

        if (cpu.Contains("i7") || cpu.Contains("ryzen 7") || cpu.Contains("ultra 7") || cpu.Contains("m3 pro") || cpu.Contains("m2 pro"))
        {
            return 85;
        }

        if (cpu.Contains("i5") || cpu.Contains("ryzen 5") || cpu.Contains("ultra 5") || cpu.Contains("m3") || cpu.Contains("m2") || cpu.Contains("m1"))
        {
            return 70;
        }

        if (cpu.Contains("i3") || cpu.Contains("ryzen 3"))
        {
            return 45;
        }

        return 60;
    }

    private static double RamScore(string? ram)
    {
        int gb = ExtractFirstNumber(ram);

        if (gb >= 32)
        {
            return 100;
        }

        if (gb >= 16)
        {
            return 85;
        }

        if (gb >= 8)
        {
            return 60;
        }

        if (gb >= 4)
        {
            return 35;
        }

        return 50;
    }

    private static double StorageScore(string? storage)
    {
        if (string.IsNullOrWhiteSpace(storage))
        {
            return 50;
        }

        storage = storage.ToLower();

        double score = 50;

        if (storage.Contains("2tb"))
        {
            score = 100;
        }
        else if (storage.Contains("1tb") || storage.Contains("1024"))
        {
            score = 90;
        }
        else if (storage.Contains("512"))
        {
            score = 75;
        }
        else if (storage.Contains("256"))
        {
            score = 55;
        }

        if (storage.Contains("ssd") || storage.Contains("nvme"))
        {
            score += 10;
        }

        return Math.Clamp(score, 0, 100);
    }

    private static double GpuScore(string? gpu)
    {
        if (string.IsNullOrWhiteSpace(gpu))
        {
            return 40;
        }

        gpu = gpu.ToLower();

        if (gpu.Contains("4090") || gpu.Contains("4080") || gpu.Contains("4070"))
        {
            return 100;
        }

        if (gpu.Contains("4060") || gpu.Contains("3070") || gpu.Contains("3080"))
        {
            return 90;
        }

        if (gpu.Contains("4050") || gpu.Contains("3060") || gpu.Contains("3050"))
        {
            return 75;
        }

        if (gpu.Contains("rtx"))
        {
            return 70;
        }

        if (gpu.Contains("gtx"))
        {
            return 55;
        }

        if (gpu.Contains("iris") || gpu.Contains("radeon") || gpu.Contains("integrated") || gpu.Contains("onboard"))
        {
            return 40;
        }

        return 50;
    }

    private static double ScreenScore(string? screen)
    {
        if (string.IsNullOrWhiteSpace(screen))
        {
            return 50;
        }

        screen = screen.ToLower();

        double score = 60;

        if (screen.Contains("oled") || screen.Contains("retina"))
        {
            score += 25;
        }

        if (screen.Contains("2k") || screen.Contains("3k") || screen.Contains("4k") || screen.Contains("qhd"))
        {
            score += 15;
        }

        if (screen.Contains("144hz") || screen.Contains("165hz") || screen.Contains("120hz"))
        {
            score += 10;
        }

        if (screen.Contains("ips"))
        {
            score += 8;
        }

        return Math.Clamp(score, 0, 100);
    }

    private static double WeightScore(decimal? weight)
    {
        if (!weight.HasValue)
        {
            return 55;
        }

        var w = weight.Value;

        if (w <= 1.3m)
        {
            return 100;
        }

        if (w <= 1.6m)
        {
            return 85;
        }

        if (w <= 2.0m)
        {
            return 65;
        }

        if (w <= 2.5m)
        {
            return 45;
        }

        return 25;
    }

    private static double PriceScore(decimal price, decimal? maxBudget, decimal? minBudget)
    {
        if (!maxBudget.HasValue && !minBudget.HasValue)
        {
            return 70;
        }

        var min = minBudget ?? 0;
        var max = maxBudget ?? decimal.MaxValue;

        if (price >= min && price <= max)
        {
            return 100;
        }

        if (maxBudget.HasValue && price <= maxBudget.Value * 1.05m && price >= min)
        {
            return 80;
        }

        if (minBudget.HasValue && price < minBudget.Value)
        {
            return 35;
        }

        if (maxBudget.HasValue && price > maxBudget.Value)
        {
            return 45;
        }

        return 60;
    }

    private static int ExtractFirstNumber(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return 0;
        }

        var digits = "";
        foreach (var c in text)
        {
            if (char.IsDigit(c))
            {
                digits += c;
            }
            else if (digits.Length > 0)
            {
                break;
            }
        }

        return int.TryParse(digits, out int number) ? number : 0;
    }

    private static bool CategoryMatchesNeed(string? category, string? need)
    {
        if (string.IsNullOrWhiteSpace(category) || string.IsNullOrWhiteSpace(need))
        {
            return false;
        }

        var c = category.Trim().ToLower();
        var n = need.Trim().ToLower();

        return n switch
        {
            "gaming" =>
                c.Contains("gaming") ||
                c.Contains("game"),

            "programming" =>
                c.Contains("programming") ||
                c.Contains("lập trình") ||
                c.Contains("lap trinh") ||
                c.Contains("developer") ||
                c.Contains("dev") ||
                c.Contains("văn phòng") ||
                c.Contains("van phong") ||
                c.Contains("office"),

            "graphic" =>
                c.Contains("graphic") ||
                c.Contains("đồ họa") ||
                c.Contains("do hoa") ||
                c.Contains("thiết kế") ||
                c.Contains("thiet ke") ||
                c.Contains("creator") ||
                c.Contains("render"),

            "office" =>
                c.Contains("office") ||
                c.Contains("văn phòng") ||
                c.Contains("van phong") ||
                c.Contains("học tập") ||
                c.Contains("hoc tap") ||
                c.Contains("sinh viên") ||
                c.Contains("sinh vien"),

            _ => false
        };
    }
    private static string NormalizeBrand(string? brand)
    {
        if (string.IsNullOrWhiteSpace(brand))
        {
            return "";
        }

        brand = brand.Trim().ToLower();

        if (brand.Contains("macbook") || brand.Contains("apple"))
        {
            return "apple";
        }

        if (brand.Contains("asus"))
        {
            return "asus";
        }

        if (brand.Contains("acer"))
        {
            return "acer";
        }

        if (brand.Contains("dell") || brand.Contains("xps") || brand.Contains("inspiron") || brand.Contains("latitude"))
        {
            return "dell";
        }

        if (brand.Contains("hp") || brand.Contains("pavilion") || brand.Contains("spectre") || brand.Contains("victus"))
        {
            return "hp";
        }

        if (brand.Contains("lenovo") || brand.Contains("thinkpad") || brand.Contains("ideapad") || brand.Contains("loq"))
        {
            return "lenovo";
        }

        if (brand.Contains("msi"))
        {
            return "msi";
        }

        if (brand.Contains("lg") || brand.Contains("gram"))
        {
            return "lg";
        }

        if (brand.Contains("samsung") || brand.Contains("galaxy book"))
        {
            return "samsung";
        }

        if (brand.Contains("huawei") || brand.Contains("matebook"))
        {
            return "huawei";
        }

        return brand;
    }

    private static double BatteryScore(string? battery)
    {
        if (string.IsNullOrWhiteSpace(battery))
        {
            return 55;
        }

        battery = battery.ToLower();

        int number = ExtractFirstNumber(battery);

        if (battery.Contains("wh"))
        {
            if (number >= 90) return 100;
            if (number >= 70) return 90;
            if (number >= 56) return 75;
            if (number >= 45) return 60;
            return 45;
        }

        if (battery.Contains("giờ") || battery.Contains("hour"))
        {
            if (number >= 10) return 100;
            if (number >= 8) return 85;
            if (number >= 6) return 70;
            if (number >= 4) return 55;
            return 40;
        }

        return 55;
    }



    private static string GetBrandName(Laptop laptop)
    {
        return laptop.BrandInfo?.Name ?? "";
    }

    private static string GetCategoryName(Laptop laptop)
    {
        return laptop.CategoryInfo?.Name ?? "";
    }


}