using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.ViewModels;
using WebsiteLaptop.Services;
using System.Text.Json;

namespace WebsiteLaptop.Controllers;

[Authorize(Roles = "user")]
public class OrderController : Controller
{
    private readonly AppDbContext _context;
    private readonly ZaloPayPaymentService _zaloPayPaymentService;


    public OrderController(AppDbContext context, ZaloPayPaymentService zaloPayPaymentService)
    {
        _context = context;
        _zaloPayPaymentService = zaloPayPaymentService;
    }

    private int GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.Parse(userId!);
    }

    private static DateTime GetVietnamTime()
    {
        var vietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, vietnamTimeZone);
    }

    private async Task<List<CartItemVM>> BuildCartItemsFromDatabase(int userId)
    {
        var model = new List<CartItemVM>();

        var cart = await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Laptop)
                    .ThenInclude(l => l!.Images)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null || !cart.CartItems.Any())
        {
            return model;
        }

        bool hasChanged = false;

        foreach (var item in cart.CartItems.ToList())
        {
            var laptop = item.Laptop;

            if (laptop == null || !laptop.IsSelling || laptop.Stock <= 0)
            {
                _context.CartItems.Remove(item);
                hasChanged = true;
                continue;
            }

            var quantity = Math.Clamp(item.Quantity, 1, laptop.Stock);

            if (quantity != item.Quantity)
            {
                item.Quantity = quantity;
                hasChanged = true;
            }

            if (item.UnitPrice != laptop.Price)
            {
                item.UnitPrice = laptop.Price;
                hasChanged = true;
            }

            var image = laptop.Images.FirstOrDefault(x => x.IsPrimary)?.url
                        ?? laptop.Images.FirstOrDefault()?.url;

            model.Add(new CartItemVM
            {
                LaptopId = laptop.LaptopId,
                Name = laptop.Name,
                Image = image,
                Price = laptop.Price,
                Quantity = quantity
            });
        }

        if (hasChanged)
        {
            await _context.SaveChangesAsync();
        }

        return model;
    }

    private async Task<CheckoutVM> BuildCheckoutVMFromDatabase(int userId, CheckoutVM? input = null)
    {
        var model = input ?? new CheckoutVM();

        if (input == null)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.UserId == userId);

            if (user != null)
            {
                model.RecipientName = user.FullName ?? "";
                model.RecipientPhone = user.Phone ?? "";
                model.RecipientAddress = user.Address ?? "";
                model.PaymentMethod = "cod";
            }
        }

        model.Items = await BuildCartItemsFromDatabase(userId);

        return model;
    }

    private async Task ClearDatabaseCartAsync(int userId)
    {
        var cart = await _context.Carts
            .Include(c => c.CartItems)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart != null && cart.CartItems.Any())
        {
            _context.CartItems.RemoveRange(cart.CartItems);
            await _context.SaveChangesAsync();
        }
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        int userId = GetCurrentUserId();

        var model = await BuildCheckoutVMFromDatabase(userId);

        if (!model.Items.Any())
        {
            TempData["Error"] = "Giỏ hàng của bạn đang trống.";
            return RedirectToAction("Index", "Cart");
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutVM model)
    {
        int userId = GetCurrentUserId();

        var cart = await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Laptop)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null || !cart.CartItems.Any())
        {
            TempData["Error"] = "Giỏ hàng của bạn đang trống.";
            return RedirectToAction("Index", "Cart");
        }

        if (string.IsNullOrWhiteSpace(model.RecipientName))
        {
            ModelState.AddModelError(nameof(model.RecipientName), "Vui lòng nhập họ tên người nhận.");
        }

        if (string.IsNullOrWhiteSpace(model.RecipientPhone))
        {
            ModelState.AddModelError(nameof(model.RecipientPhone), "Vui lòng nhập số điện thoại.");
        }

        if (string.IsNullOrWhiteSpace(model.RecipientAddress))
        {
            ModelState.AddModelError(nameof(model.RecipientAddress), "Vui lòng nhập địa chỉ nhận hàng.");
        }

        if (model.PaymentMethod != "cod" && model.PaymentMethod != "zalopay")
        {
            ModelState.AddModelError(nameof(model.PaymentMethod), "Phương thức thanh toán không hợp lệ.");
        }

        var orderItems = new List<(Laptop Laptop, int Quantity, decimal UnitPrice)>();

        foreach (var item in cart.CartItems.ToList())
        {
            var laptop = item.Laptop;

            if (laptop == null || !laptop.IsSelling)
            {
                ModelState.AddModelError("", "Một sản phẩm trong giỏ hàng không còn được bán.");
                continue;
            }

            if (laptop.Stock <= 0)
            {
                ModelState.AddModelError("", $"Sản phẩm {laptop.Name} hiện đã hết hàng.");
                continue;
            }

            if (item.Quantity > laptop.Stock)
            {
                ModelState.AddModelError("", $"Sản phẩm {laptop.Name} không đủ số lượng tồn kho.");
                continue;
            }

            var quantity = Math.Max(1, item.Quantity);

            orderItems.Add((laptop, quantity, laptop.Price));
        }

        if (!orderItems.Any())
        {
            ModelState.AddModelError("", "Giỏ hàng không còn sản phẩm hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            var reloadModel = await BuildCheckoutVMFromDatabase(userId, model);
            return View(reloadModel);
        }

        var total = orderItems.Sum(x => x.UnitPrice * x.Quantity);

        var order = new Order
        {
            UserId = userId,
            RecipientName = model.RecipientName.Trim(),
            RecipientPhone = model.RecipientPhone.Trim(),
            RecipientAddress = model.RecipientAddress.Trim(),
            Note = model.Note,
            PaymentMethod = model.PaymentMethod,
            PaymentStatus = "unpaid",
            Status = "Cho xac nhan",
            ShippingFee = 0,
            TotalAmount = total,
            CreatedAt = GetVietnamTime()
        };

        foreach (var item in orderItems)
        {
            order.OrderItems.Add(new OrderItem
            {
                LaptopId = item.Laptop.LaptopId,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            });

            item.Laptop.Stock -= item.Quantity;
        }

        _context.Orders.Add(order);

        await _context.SaveChangesAsync();

        if (model.PaymentMethod == "zalopay")
        {
            var amount = (long)Math.Round(total, 0);
            var appUser = $"user_{userId}";
            var description = $"Thanh toán đơn hàng #{order.OrderId}";

            var zaloPayResult = await _zaloPayPaymentService.CreateOrderAsync(
                order.OrderId,
                amount,
                appUser,
                description
            );

            if (!zaloPayResult.Success || string.IsNullOrWhiteSpace(zaloPayResult.OrderUrl))
            {
                order.Status = "Da huy";

                foreach (var item in orderItems)
                {
                    item.Laptop.Stock += item.Quantity;
                }

                await _context.SaveChangesAsync();

                TempData["Error"] = "Không thể tạo thanh toán ZaloPay: " + zaloPayResult.ReturnMessage;
                return RedirectToAction("Checkout");
            }

            await ClearDatabaseCartAsync(userId);

            return Redirect(zaloPayResult.OrderUrl);
        }

        await ClearDatabaseCartAsync(userId);

        TempData["Success"] = "Đặt hàng thành công. Đơn hàng của bạn đang chờ xác nhận.";

        return RedirectToAction("Success", new { id = order.OrderId });
    }

    [HttpGet]
    public async Task<IActionResult> Success(int id)
    {
        int userId = GetCurrentUserId();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
            .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    public async Task<IActionResult> MyOrders(string? q, string? status, int page = 1)
    {
        int userId = GetCurrentUserId();

        const int pageSize = 5;

        if (page < 1)
        {
            page = 1;
        }

        var baseQuery = _context.Orders
            .Where(o => o.UserId == userId);

        ViewBag.TotalOrders = await baseQuery.CountAsync();
        ViewBag.WaitingOrders = await baseQuery.CountAsync(o => o.Status == "Cho xac nhan");
        ViewBag.ShippingOrders = await baseQuery.CountAsync(o => o.Status == "Dang giao hang");
        ViewBag.CompletedOrders = await baseQuery.CountAsync(o => o.Status == "Da giao");

        var query = _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
                    .ThenInclude(l => l!.Images)
            .Where(o => o.UserId == userId)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var keyword = q.Trim()
                .Replace("#DH-", "", StringComparison.OrdinalIgnoreCase)
                .Replace("DH-", "", StringComparison.OrdinalIgnoreCase)
                .Replace("#", "");

            if (int.TryParse(keyword, out int orderId))
            {
                query = query.Where(o => o.OrderId == orderId);
            }
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(o => o.Status == status);
        }

        int totalItems = await query.CountAsync();
        int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        if (totalPages > 0 && page > totalPages)
        {
            page = totalPages;
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.Q = q;
        ViewBag.Status = status;

        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalItems = totalItems;
        ViewBag.TotalPages = totalPages;

        return View(orders);
    }

    public async Task<IActionResult> Details(int id)
    {
        int userId = GetCurrentUserId();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
                    .ThenInclude(l => l!.Images)
            .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        int userId = GetCurrentUserId();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
            .FirstOrDefaultAsync(o => o.OrderId == id && o.UserId == userId);

        if (order == null)
        {
            return NotFound();
        }

        if (order.Status != "Cho xac nhan")
        {
            TempData["Error"] = "Chỉ có thể hủy đơn hàng khi đơn còn đang chờ xác nhận.";
            return RedirectToAction("Details", new { id });
        }

        if (order.PaymentStatus == "paid")
        {
            TempData["Error"] = "Đơn hàng đã thanh toán cần liên hệ cửa hàng để được hỗ trợ hủy và hoàn tiền.";
            return RedirectToAction("Details", new { id });
        }

        order.Status = "Da huy";


        foreach (var item in order.OrderItems)
        {
            if (item.Laptop != null)
            {
                item.Laptop.Stock += item.Quantity;
            }
        }

        await _context.SaveChangesAsync();

        TempData["Success"] = "Đã hủy đơn hàng thành công.";
        return RedirectToAction("Details", new { id });
    }

    private static int? GetLocalOrderIdFromZaloPayTransId(string? appTransId)
    {
        if (string.IsNullOrWhiteSpace(appTransId))
        {
            return null;
        }
        var parts = appTransId.Split('_', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length >= 2 && int.TryParse(parts[1], out int orderId))
        {
            return orderId;
        }

        return null;
    }

    private async Task MarkOrderPaidAsync(Order order)
    {
        if (order.PaymentStatus == "paid")
        {
            return;
        }

        order.PaymentStatus = "paid";

        if (order.Status == "Da huy")
        {
            order.Status = "Cho xac nhan";
        }

        await _context.SaveChangesAsync();
    }

    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> ZaloPayCallback([FromBody] ZaloPayCallbackRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Data) ||
            string.IsNullOrWhiteSpace(request.Mac))
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid callback data"
            });
        }

        var validMac = _zaloPayPaymentService.VerifyCallback(request.Data, request.Mac);

        if (!validMac)
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid mac"
            });
        }

        ZaloPayCallbackData? callbackData;

        try
        {
            callbackData = JsonSerializer.Deserialize<ZaloPayCallbackData>(
                request.Data,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                }
            );
        }
        catch
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid data format"
            });
        }

        if (callbackData == null)
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid data"
            });
        }

        var localOrderId = GetLocalOrderIdFromZaloPayTransId(callbackData.AppTransId);

        if (localOrderId == null)
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid app_trans_id"
            });
        }

        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
            .FirstOrDefaultAsync(o => o.OrderId == localOrderId.Value);

        if (order == null)
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Order not found"
            });
        }

        if ((long)Math.Round(order.TotalAmount, 0) != callbackData.Amount)
        {
            return Json(new
            {
                return_code = -1,
                return_message = "Invalid amount"
            });
        }

        await MarkOrderPaidAsync(order);

        return Json(new
        {
            return_code = 1,
            return_message = "success"
        });
    }

    [HttpGet]
    public async Task<IActionResult> ZaloPayReturn(
    string? apptransid,
    string? app_trans_id,
    int? status)
    {
        var transId = !string.IsNullOrWhiteSpace(apptransid)
            ? apptransid
            : app_trans_id;

        var localOrderId = GetLocalOrderIdFromZaloPayTransId(transId);

        if (localOrderId == null)
        {
            TempData["Info"] = "Đã quay lại từ ZaloPay. Bạn có thể kiểm tra trạng thái đơn hàng trong lịch sử đơn hàng.";
            return RedirectToAction("MyOrders");
        }

        int userId = GetCurrentUserId();

        var order = await _context.Orders
            .FirstOrDefaultAsync(o => o.OrderId == localOrderId.Value && o.UserId == userId);

        if (order == null)
        {
            return NotFound();
        }

        if (order.PaymentStatus == "paid")
        {
            TempData["Success"] = "Thanh toán ZaloPay thành công. Đơn hàng của bạn đang chờ xác nhận.";
            return RedirectToAction("Success", new { id = order.OrderId });
        }

        TempData["Info"] = "Đơn hàng đã được tạo. Hệ thống đang chờ xác nhận thanh toán từ ZaloPay.";
        return RedirectToAction("Details", new { id = order.OrderId });
    }
}
