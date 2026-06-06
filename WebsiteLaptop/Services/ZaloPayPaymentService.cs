using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WebsiteLaptop.Services;

public class ZaloPayPaymentService
{
    private readonly IConfiguration _config;
    private readonly HttpClient _httpClient;

    public ZaloPayPaymentService(IConfiguration config, IHttpClientFactory httpClientFactory)
    {
        _config = config;
        _httpClient = httpClientFactory.CreateClient();
    }

    public async Task<ZaloPayCreateOrderResult> CreateOrderAsync(
        int localOrderId,
        long amount,
        string appUser,
        string description)
    {
        var appId = _config["ZaloPay:AppId"] ?? "";
        var key1 = _config["ZaloPay:Key1"] ?? "";
        var createOrderUrl = _config["ZaloPay:CreateOrderUrl"] ?? "";
        var redirectUrl = _config["ZaloPay:RedirectUrl"] ?? "";
        var callbackUrl = _config["ZaloPay:CallbackUrl"] ?? "";

        var appTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var vietnamNow = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            DateTime.UtcNow,
            "SE Asia Standard Time"
        );

        var appTransId = $"{vietnamNow:yyMMdd}_{localOrderId}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

        var embedDataObj = new
        {
            redirecturl = redirectUrl,
            merchantinfo = $"order_{localOrderId}"
        };

        var itemObj = new[]
        {
            new
            {
                itemid = localOrderId.ToString(),
                itemname = $"Don hang #{localOrderId}",
                itemprice = amount,
                itemquantity = 1
            }
        };

        var embedData = JsonSerializer.Serialize(embedDataObj);
        var item = JsonSerializer.Serialize(itemObj);

        var rawData = $"{appId}|{appTransId}|{appUser}|{amount}|{appTime}|{embedData}|{item}";
        var mac = HmacSha256(rawData, key1);

        var formData = new Dictionary<string, string>
        {
            ["app_id"] = appId,
            ["app_user"] = appUser,
            ["app_time"] = appTime.ToString(),
            ["amount"] = amount.ToString(),
            ["app_trans_id"] = appTransId,
            ["embed_data"] = embedData,
            ["item"] = item,
            ["description"] = description,
            ["bank_code"] = "zalopayapp",
            ["callback_url"] = callbackUrl,
            ["mac"] = mac
        };

        var response = await _httpClient.PostAsync(
            createOrderUrl,
            new FormUrlEncodedContent(formData)
        );

        var responseText = await response.Content.ReadAsStringAsync();

        var result = JsonSerializer.Deserialize<ZaloPayCreateOrderResponse>(
            responseText,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }
        );

        return new ZaloPayCreateOrderResult
        {
            Success = response.IsSuccessStatusCode
                      && result != null
                      && result.ReturnCode == 1
                      && !string.IsNullOrWhiteSpace(result.OrderUrl),
            AppTransId = appTransId,
            OrderUrl = result?.OrderUrl,
            ReturnCode = result?.ReturnCode ?? -1,
            ReturnMessage = result?.ReturnMessage ?? "Không nhận được phản hồi hợp lệ từ ZaloPay.",
            RawResponse = responseText
        };
    }

    public bool VerifyCallback(string data, string mac)
    {
        var key2 = _config["ZaloPay:Key2"] ?? "";
        var expectedMac = HmacSha256(data, key2);

        return string.Equals(expectedMac, mac, StringComparison.OrdinalIgnoreCase);
    }

    private static string HmacSha256(string data, string key)
    {
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var dataBytes = Encoding.UTF8.GetBytes(data);

        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(dataBytes);

        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
}

public class ZaloPayCreateOrderResponse
{
    [JsonPropertyName("return_code")]
    public int ReturnCode { get; set; }

    [JsonPropertyName("return_message")]
    public string ReturnMessage { get; set; } = "";

    [JsonPropertyName("order_url")]
    public string? OrderUrl { get; set; }

    [JsonPropertyName("zp_trans_token")]
    public string? ZpTransToken { get; set; }
}

public class ZaloPayCreateOrderResult
{
    public bool Success { get; set; }
    public string AppTransId { get; set; } = "";
    public string? OrderUrl { get; set; }
    public int ReturnCode { get; set; }
    public string ReturnMessage { get; set; } = "";
    public string RawResponse { get; set; } = "";
}