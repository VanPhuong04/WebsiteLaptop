using System.Text;
using System.Text.Json;
using WebsiteLaptop.ViewModels;
using System.Text.RegularExpressions;

namespace WebsiteLaptop.Services;

public class GeminiIntentService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public GeminiIntentService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<AiLaptopIntentVM> AnalyzeLaptopNeedAsync(string userMessage)
    {
        if (string.IsNullOrWhiteSpace(userMessage))
        {
            return new AiLaptopIntentVM
            {
                IntentType = "nonsense",
                Need = "general",
                Budget = null,
                Brand = null,
                Priorities = new List<string>(),
                Reply = "Bạn hãy nhập nhu cầu mua laptop để mình tư vấn nhé."
            };
        }

        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return FallbackAnalyze(userMessage);
        }

        var model = _configuration["Gemini:Model"] ?? "gemini-2.0-flash";

        var prompt = BuildPrompt(userMessage);

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new
                        {
                            text = prompt
                        }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2,
                responseMimeType = "application/json"
            }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(
                JsonSerializer.Serialize(requestBody),
                Encoding.UTF8,
                "application/json"
            );

            using var response = await _httpClient.SendAsync(request);
            var responseText = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                return FallbackAnalyze(userMessage);
            }

            var outputText = ExtractGeminiText(responseText);

            if (string.IsNullOrWhiteSpace(outputText))
            {
                return FallbackAnalyze(userMessage);
            }

            outputText = CleanJson(outputText);

            var intent = JsonSerializer.Deserialize<AiLaptopIntentVM>(
                outputText,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            );

            if (intent == null)
            {
                return FallbackAnalyze(userMessage);
            }

            intent.IntentType = NormalizeIntentType(intent.IntentType);

            if (intent.IntentType != "laptop_need")
            {
                intent.Need = "general";
                intent.MinBudget = null;
                intent.Budget = null;
                intent.Brand = null;
                intent.Priorities = new List<string>();

                if (string.IsNullOrWhiteSpace(intent.Reply))
                {
                    intent.Reply = BuildDefaultReply(intent.IntentType);
                }

                return intent;
            }

            intent.Need = NormalizeNeed(intent.Need);
            intent.Priorities = NormalizePriorities(intent.Priorities);
            intent.Brand = NormalizeBrandName(intent.Brand);

            if (string.IsNullOrWhiteSpace(intent.Brand))
            {
                intent.Brand = ExtractBrand(userMessage);
            }

            ApplyTargetBudgetRange(intent, userMessage);

            return intent;
        }
        catch
        {
            return FallbackAnalyze(userMessage);
        }
    }

    private static string BuildPrompt(string userMessage)
    {
        return $$"""
        Bạn là AI phân loại ý định và phân tích nhu cầu mua laptop cho website bán laptop.

        Nhiệm vụ:
        Đọc câu người dùng và trả về DUY NHẤT một JSON object.
        Không giải thích thêm.
        Không dùng markdown.
        Không thêm ```json.

        Các IntentType hợp lệ:
        - smalltalk: người dùng chào hỏi, cảm ơn, hỏi bạn là ai, hỏi bạn làm được gì.
        - laptop_need: người dùng có nhu cầu mua, tìm, tư vấn, so sánh laptop hoặc nhắc ngân sách, hãng, cấu hình, mục đích dùng laptop.
        - out_of_scope: người dùng hỏi ngoài phạm vi tư vấn laptop, ví dụ thời tiết, bóng đá, nấu ăn, chính trị, lập trình web, sửa code...
        - nonsense: câu vô nghĩa, gõ bừa, không có ý nghĩa rõ ràng, ví dụ "adfafafdsfasfdafasda".

        Các nhóm nhu cầu laptop hợp lệ:
        - programming: lập trình, học IT, code, Visual Studio, Android Studio
        - gaming: chơi game, gaming, FPS, Valorant, LOL, Genshin
        - office: văn phòng, học tập, sinh viên, Word, Excel, họp online
        - graphic: thiết kế đồ họa, Photoshop, Illustrator, render, dựng video
        - general: không rõ nhu cầu

        JSON format bắt buộc:
        {
          "IntentType": "smalltalk | laptop_need | out_of_scope | nonsense",
          "Need": "programming | gaming | office | graphic | general",
          "MinBudget": số tiền VND thấp nhất nếu người dùng nói khoảng giá, nếu không có thì null,
          "Budget": số tiền VND cao nhất nếu có, nếu không có thì null,
          "Brand": hãng laptop nếu người dùng nhắc đến, nếu không có thì null,
          "Priorities": ["cpu", "ram", "ssd", "gpu", "screen", "weight", "battery", "price"],
          "Reply": "câu trả lời ngắn gọn bằng tiếng Việt nếu IntentType không phải laptop_need, nếu là laptop_need thì để null"
        }

        Quy tắc phân loại:
        - Nếu người dùng chỉ chào hỏi, cảm ơn, hỏi bạn là ai, hỏi bạn làm được gì thì IntentType = "smalltalk".
        - Nếu người dùng hỏi ngoài phạm vi laptop như thời tiết, bóng đá, nấu ăn, lập trình web, chính trị, sửa code thì IntentType = "out_of_scope".
        - Nếu câu người dùng là chuỗi vô nghĩa, gõ bừa, không có nghĩa rõ ràng như "adfafafdsfasfdafasda" thì IntentType = "nonsense".
        - Nếu người dùng có nhu cầu tư vấn, tìm, mua, so sánh laptop hoặc nhắc ngân sách/cấu hình/hãng laptop thì IntentType = "laptop_need".
        - Vì đây là chatbot của website bán laptop, nếu câu người dùng chỉ nhắc đến giá tiền/ngân sách như "dưới 20 triệu", "tầm 15 triệu", "25 triệu", "khoảng 30tr" thì vẫn hiểu là đang hỏi mua laptop, IntentType = "laptop_need".
        - Các từ đời thường như "lap", "máy", "con máy", "mẫu", "có con nào", "còn máy nào", "mi có lap..." đều được hiểu là laptop nếu đi kèm giá tiền, ngân sách, cấu hình hoặc nhu cầu sử dụng.
        - Câu "có lap 5 triệu không" nghĩa là người dùng hỏi có laptop khoảng/tối đa 5 triệu không.
        - Câu "máy tầm giá 25 triệu" nghĩa là người dùng muốn tìm laptop khoảng 25 triệu.
        - Câu "dưới 20 triệu" nghĩa là người dùng muốn tìm laptop có giá không quá 20 triệu.
        - Chỉ khi IntentType = "laptop_need" thì mới phân tích Need, Budget, Brand, Priorities.
        - Nếu IntentType khác "laptop_need" thì Need = "general", Budget = null, Brand = null, Priorities = [].
        - Reply phải thân thiện, ngắn gọn, đúng vai trò trợ lý tư vấn laptop.

        Quy tắc ngân sách:
        - Nếu người dùng nói "20 triệu" thì Budget = 20000000.
        - Nếu người dùng nói "dưới 25 triệu" thì Budget = 25000000.
        - Nếu người dùng nói "tầm 15tr" thì Budget = 15000000.
        - Nếu người dùng không nhắc ngân sách thì Budget = null.
        - Nếu người dùng nói "từ 25 đến 30 triệu" thì MinBudget = 25000000 và Budget = 30000000.
        - Nếu người dùng nói "25-30tr" thì MinBudget = 25000000 và Budget = 30000000.
        - Nếu người dùng nói "dưới 25 triệu" thì MinBudget = null và Budget = 25000000.
        - Nếu người dùng nói "trên 25 triệu" thì MinBudget = 25000000 và Budget = null.
        - Nếu người dùng chỉ nói một mức tiền như "15 triệu", "20 triệu", "30 triệu", "tầm 25 triệu", "khoảng 18 triệu" mà không nói "dưới" thì hiểu là ngân sách mục tiêu.
        - Khi đó MinBudget = 70% của Budget và Budget = số tiền người dùng nhập.
        - Ví dụ "laptop văn phòng 20 triệu" thì MinBudget = 14000000 và Budget = 20000000.

        Quy tắc ưu tiên:
        - Nếu người dùng nói "nhẹ", "dễ mang đi", thêm "weight".
        - Nếu người dùng nói "pin lâu", thêm "battery".
        - Nếu người dùng nói "rẻ", "tiết kiệm", thêm "price".
        - Nếu nhu cầu là gaming, ưu tiên "gpu", "cpu", "ram".
        - Nếu nhu cầu là programming, ưu tiên "cpu", "ram", "ssd".
        - Nếu nhu cầu là graphic, ưu tiên "gpu", "screen", "ram", "cpu".
        - Nếu nhu cầu là office, ưu tiên "price", "weight", "screen", "battery".

        Quy tắc hãng:
        - Nếu người dùng nhắc đến Dell, Asus, Acer, HP, Lenovo, MSI, Apple, MacBook, LG, Samsung, Huawei thì đưa vào Brand.
        - Nếu người dùng nói MacBook thì Brand = "Apple".
        - Nếu người dùng không nhắc hãng thì Brand = null.
        - Không bịa hãng nếu người dùng không nhắc đến.

        Ví dụ:
        Câu: "chào bạn"
        JSON:
        {
          "IntentType": "smalltalk",
          "Need": "general",
          "Budget": null,
          "Brand": null,
          "Priorities": [],
          "Reply": "Xin chào! Mình là trợ lý AI tư vấn laptop. Bạn hãy cho mình biết nhu cầu sử dụng hoặc ngân sách để mình gợi ý sản phẩm phù hợp nhé."
        }

        Câu: "adfafafdsfasfdafasda"
        JSON:
        {
          "IntentType": "nonsense",
          "Need": "general",
          "Budget": null,
          "Brand": null,
          "Priorities": [],
          "Reply": "Mình chưa hiểu rõ nội dung bạn nhập. Bạn có thể nhập nhu cầu mua laptop cụ thể hơn không?"
        }

        Câu: "hôm nay thời tiết thế nào"
        JSON:
        {
          "IntentType": "out_of_scope",
          "Need": "general",
          "Budget": null,
          "Brand": null,
          "Priorities": [],
          "Reply": "Mình chỉ hỗ trợ tư vấn chọn laptop. Bạn có thể hỏi mình về laptop học tập, văn phòng, gaming hoặc đồ họa nhé."
        }

        Câu: "mình cần laptop gaming 30 triệu"
        JSON:
        {
          "IntentType": "laptop_need",
          "Need": "gaming",
          "Budget": 30000000,
          "Brand": null,
          "Priorities": ["gpu", "cpu", "ram"],
          "Reply": null
        }

        Câu người dùng:
        "{{userMessage}}"
        """;
    }

    private static string ExtractGeminiText(string responseText)
    {
        using var document = JsonDocument.Parse(responseText);
        var root = document.RootElement;

        if (!root.TryGetProperty("candidates", out var candidates))
        {
            return "";
        }

        var firstCandidate = candidates.EnumerateArray().FirstOrDefault();

        if (firstCandidate.ValueKind == JsonValueKind.Undefined)
        {
            return "";
        }

        if (!firstCandidate.TryGetProperty("content", out var content))
        {
            return "";
        }

        if (!content.TryGetProperty("parts", out var parts))
        {
            return "";
        }

        var firstPart = parts.EnumerateArray().FirstOrDefault();

        if (firstPart.ValueKind == JsonValueKind.Undefined)
        {
            return "";
        }

        if (!firstPart.TryGetProperty("text", out var text))
        {
            return "";
        }

        return text.GetString() ?? "";
    }

    private static string CleanJson(string text)
    {
        text = text.Trim();

        if (text.StartsWith("```json"))
        {
            text = text.Replace("```json", "").Replace("```", "").Trim();
        }
        else if (text.StartsWith("```"))
        {
            text = text.Replace("```", "").Trim();
        }

        return text;
    }

    private static string NormalizeNeed(string? need)
    {
        need = (need ?? "general").Trim().ToLower();

        return need switch
        {
            "programming" => "programming",
            "gaming" => "gaming",
            "office" => "office",
            "graphic" => "graphic",
            _ => "general"
        };
    }

    private static List<string> NormalizePriorities(List<string>? priorities)
    {
        var validPriorities = new HashSet<string>
        {
            "cpu",
            "ram",
            "ssd",
            "gpu",
            "screen",
            "weight",
            "battery",
            "price"
        };

        if (priorities == null)
        {
            return new List<string>();
        }

        return priorities
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLower())
            .Where(p => validPriorities.Contains(p))
            .Distinct()
            .ToList();
    }

    private static AiLaptopIntentVM FallbackAnalyze(string message)
    {
        var text = (message ?? "").Trim().ToLower();

        if (string.IsNullOrWhiteSpace(text))
        {
            return CreateNonLaptopIntent("nonsense", "Bạn hãy nhập nhu cầu mua laptop để mình tư vấn nhé.");
        }

        if (IsBasicSmallTalk(text))
        {
            return CreateNonLaptopIntent(
                "smalltalk",
                "Xin chào! Mình là trợ lý AI tư vấn laptop. Bạn hãy cho mình biết nhu cầu sử dụng, ngân sách hoặc hãng yêu thích để mình gợi ý sản phẩm phù hợp nhé."
            );
        }

        if (!HasBasicLaptopKeyword(text))
        {
            var type = IsLikelyNonsense(text) ? "nonsense" : "out_of_scope";

            return CreateNonLaptopIntent(type, BuildDefaultReply(type));
        }

        var budgetRange = ExtractBudgetRange(text);

        var intent = new AiLaptopIntentVM
        {
            IntentType = "laptop_need",
            Need = DetectNeed(text),
            MinBudget = budgetRange.minBudget,
            Budget = budgetRange.maxBudget ?? ExtractBudget(text),
            Brand = ExtractBrand(text),
            Priorities = DetectPriorities(text),
            Reply = null
        };

        ApplyTargetBudgetRange(intent, message);

        return intent;
    }

    private static decimal? ExtractBudget(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        var text = message.ToLower();

        var match = Regex.Match(
            text,
            @"(\d+(?:[.,]\d+)?)\s*(triệu|tr)\b",
            RegexOptions.IgnoreCase
        );

        if (match.Success)
        {
            var numberText = match.Groups[1].Value.Replace(",", ".");

            if (decimal.TryParse(
                numberText,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number))
            {
                return number * 1_000_000;
            }
        }

        var moneyText = text.Replace(".", "").Replace(",", "");
        var vndMatch = Regex.Match(moneyText, @"\b\d{7,}\b");

        if (vndMatch.Success && decimal.TryParse(vndMatch.Value, out var vnd))
        {
            return vnd;
        }

        return null;
    }

    private static string? ExtractBrand(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return null;
        }

        message = message.ToLower();

        if (message.Contains("dell") ||
            message.Contains("xps") ||
            message.Contains("inspiron") ||
            message.Contains("latitude"))
        {
            return "Dell";
        }

        if (message.Contains("asus") ||
            message.Contains("rog") ||
            message.Contains("tuf") ||
            message.Contains("vivobook") ||
            message.Contains("zenbook"))
        {
            return "Asus";
        }

        if (message.Contains("acer") ||
            message.Contains("aspire") ||
            message.Contains("nitro") ||
            message.Contains("swift"))
        {
            return "Acer";
        }

        if (message.Contains("hp") ||
            message.Contains("pavilion") ||
            message.Contains("spectre") ||
            message.Contains("victus"))
        {
            return "HP";
        }

        if (message.Contains("lenovo") ||
            message.Contains("thinkpad") ||
            message.Contains("ideapad") ||
            message.Contains("loq"))
        {
            return "Lenovo";
        }

        if (message.Contains("msi"))
        {
            return "MSI";
        }

        if (message.Contains("apple") ||
            message.Contains("macbook"))
        {
            return "Apple";
        }

        if (message.Contains("lg") ||
            message.Contains("gram"))
        {
            return "LG";
        }

        if (message.Contains("samsung") ||
            message.Contains("galaxy book"))
        {
            return "Samsung";
        }

        if (message.Contains("huawei") ||
            message.Contains("matebook"))
        {
            return "Huawei";
        }

        return null;
    }

    private static string? NormalizeBrandName(string? brand)
    {
        if (string.IsNullOrWhiteSpace(brand))
        {
            return null;
        }

        var normalized = ExtractBrand(brand);

        return normalized ?? brand.Trim();
    }

    private static string NormalizeIntentType(string? intentType)
    {
        intentType = (intentType ?? "laptop_need").Trim().ToLower();

        return intentType switch
        {
            "smalltalk" => "smalltalk",
            "laptop_need" => "laptop_need",
            "out_of_scope" => "out_of_scope",
            "nonsense" => "nonsense",
            _ => "laptop_need"
        };
    }

    private static bool HasBasicLaptopKeyword(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        var text = message.Trim().ToLower();

        var hasBudgetNumber = Regex.IsMatch(
            text,
            @"\b\d+(?:[.,]\d+)?\s*(triệu|tr)\b",
            RegexOptions.IgnoreCase
        );

        var strongKeywords = new List<string>
    {
        "laptop",
        "lap",
        "máy tính",
        "may tinh",
        "notebook",
        "macbook",

        "dell",
        "asus",
        "acer",
        "hp",
        "lenovo",
        "apple",
        "msi",
        "lg",
        "samsung",
        "huawei",

        "ram",
        "cpu",
        "gpu",
        "ssd",
        "ổ cứng",
        "o cung",
        "pin",
        "màn hình",
        "man hinh",
        "card rời",
        "card roi",
        "rtx",
        "gtx",
        "ryzen",
        "intel",
        "core i3",
        "core i5",
        "core i7",
        "core i9"
    };

        foreach (var keyword in strongKeywords)
        {
            if (text.Contains(keyword))
            {
                return true;
            }
        }

        var usageKeywords = new List<string>
    {
        "gaming",
        "chơi game",
        "choi game",
        "game",
        "lập trình",
        "lap trinh",
        "code",
        "học it",
        "hoc it",
        "văn phòng",
        "van phong",
        "học tập",
        "hoc tap",
        "sinh viên",
        "sinh vien",
        "đồ họa",
        "do hoa",
        "thiết kế",
        "thiet ke",
        "photoshop",
        "illustrator",
        "render",
        "dựng video",
        "dung video",
        "dựng phim",
        "dung phim"
    };

        foreach (var keyword in usageKeywords)
        {
            if (text.Contains(keyword))
            {
                return true;
            }
        }

        var priceWords = new List<string>
    {
        "mua",
        "tư vấn",
        "tu van",
        "gợi ý",
        "goi y",
        "đề xuất",
        "de xuat",
        "so sánh",
        "so sanh",
        "ngân sách",
        "ngan sach",
        "giá",
        "gia",
        "tầm",
        "tam",
        "khoảng",
        "khoang",
        "dưới",
        "duoi",
        "trên",
        "tren",
        "không quá",
        "khong qua",
        "máy",
        "may",
        "con nào",
        "con nao",
        "mẫu nào",
        "mau nao",
        "có",
        "co",
        "còn",
        "con"
    };

        if (hasBudgetNumber && priceWords.Any(w => text.Contains(w)))
        {
            return true;
        }

        if (hasBudgetNumber)
        {
            var wordCount = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

            if (wordCount <= 5)
            {
                return true;
            }
        }

        return false;
    }

    private static AiLaptopIntentVM CreateNonLaptopIntent(string intentType, string reply)
    {
        return new AiLaptopIntentVM
        {
            IntentType = intentType,
            Need = "general",
            Budget = null,
            Brand = null,
            Priorities = new List<string>(),
            Reply = reply
        };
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

    private static bool IsBasicSmallTalk(string text)
    {
        var smallTalks = new[]
        {
        "xin chào",
        "chào",
        "chào bạn",
        "hello",
        "hi",
        "hey",
        "alo",
        "cảm ơn",
        "thanks",
        "thank you",
        "ok",
        "oke",
        "bạn là ai",
        "bạn làm được gì"
    };

        return smallTalks.Any(p => text == p || text.StartsWith(p + " "));
    }

    private static bool IsLikelyNonsense(string text)
    {
        if (text.Length <= 2)
        {
            return true;
        }

        var hasSpace = text.Contains(' ');
        var hasDigit = text.Any(char.IsDigit);
        var hasVietnameseWord =
            text.Contains("tôi") ||
            text.Contains("mình") ||
            text.Contains("bạn") ||
            text.Contains("là") ||
            text.Contains("có") ||
            text.Contains("không") ||
            text.Contains("gì") ||
            text.Contains("sao") ||
            text.Contains("như") ||
            text.Contains("nào");

        if (!hasSpace && !hasDigit && text.Length >= 12 && !hasVietnameseWord)
        {
            return true;
        }

        return false;
    }

    private static string DetectNeed(string text)
    {
        if (ContainsAny(text, "lập trình", "code", "it", "visual studio", "android studio"))
        {
            return "programming";
        }

        if (ContainsAny(text, "game", "gaming", "valorant", "lol", "genshin", "fps"))
        {
            return "gaming";
        }

        if (ContainsAny(text, "đồ họa", "photoshop", "illustrator", "render", "video", "dựng phim"))
        {
            return "graphic";
        }

        if (ContainsAny(text, "văn phòng", "học tập", "sinh viên", "word", "excel", "họp online"))
        {
            return "office";
        }

        return "general";
    }

    private static List<string> DetectPriorities(string text)
    {
        var priorities = new List<string>();

        var need = DetectNeed(text);

        if (need == "programming")
        {
            priorities.AddRange(new[] { "cpu", "ram", "ssd" });
        }
        else if (need == "gaming")
        {
            priorities.AddRange(new[] { "gpu", "cpu", "ram" });
        }
        else if (need == "graphic")
        {
            priorities.AddRange(new[] { "gpu", "screen", "ram", "cpu" });
        }
        else if (need == "office")
        {
            priorities.AddRange(new[] { "price", "weight", "screen", "battery" });
        }

        if (ContainsAny(text, "nhẹ", "mỏng nhẹ", "mang đi", "di chuyển"))
        {
            priorities.Add("weight");
        }

        if (ContainsAny(text, "pin", "pin lâu", "trâu pin"))
        {
            priorities.Add("battery");
        }

        if (ContainsAny(text, "rẻ", "tiết kiệm", "giá tốt", "giá rẻ"))
        {
            priorities.Add("price");
        }

        if (ContainsAny(text, "ram"))
        {
            priorities.Add("ram");
        }

        if (ContainsAny(text, "cpu", "i5", "i7", "i9", "ryzen"))
        {
            priorities.Add("cpu");
        }

        if (ContainsAny(text, "gpu", "rtx", "gtx", "card rời"))
        {
            priorities.Add("gpu");
        }

        if (ContainsAny(text, "ssd", "ổ cứng"))
        {
            priorities.Add("ssd");
        }

        if (ContainsAny(text, "màn hình", "oled", "retina", "ips"))
        {
            priorities.Add("screen");
        }

        return priorities.Distinct().ToList();
    }

    private static bool ContainsAny(string text, params string[] keywords)
    {
        return keywords.Any(text.Contains);
    }

    private static void ApplyTargetBudgetRange(AiLaptopIntentVM intent, string message)
    {
        if (intent.IntentType != "laptop_need")
        {
            return;
        }

        if (!intent.Budget.HasValue)
        {
            return;
        }


        if (intent.MinBudget.HasValue)
        {
            return;
        }

        var text = (message ?? "").Trim().ToLower();

        var upperBoundWords = new[]
        {
            "dưới",
            "duoi",
            "không quá",
            "khong qua",
            "tối đa",
            "toi da",
            "nhỏ hơn",
            "nho hon",
            "rẻ hơn",
            "re hon",
            "giá rẻ",
            "gia re"
        };

        if (upperBoundWords.Any(w => text.Contains(w)))
        {
            return;
        }


        var rangeWords = new[]
        {
            "từ",
            "tu ",
            "đến",
            "den ",
            "tới",
            "-"
        };

        if (rangeWords.Any(w => text.Contains(w)))
        {
            return;
        }


        intent.MinBudget = intent.Budget.Value * 0.70m;
    }

    private static (decimal? minBudget, decimal? maxBudget) ExtractBudgetRange(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return (null, null);
        }

        var text = message.ToLower();

        var match = Regex.Match(
            text,
            @"(\d+(?:[.,]\d+)?)\s*(?:triệu|tr)?\s*(?:đến|tới|-|–|~)\s*(\d+(?:[.,]\d+)?)\s*(?:triệu|tr)"
        );

        if (!match.Success)
        {
            return (null, null);
        }

        var minText = match.Groups[1].Value.Replace(",", ".");
        var maxText = match.Groups[2].Value.Replace(",", ".");

        if (decimal.TryParse(minText, out var min) &&
            decimal.TryParse(maxText, out var max))
        {
            return (min * 1_000_000, max * 1_000_000);
        }

        return (null, null);
    }
}