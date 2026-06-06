using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.ViewModels;

namespace WebsiteLaptop.Controllers;

public class CartController : Controller
{
    private readonly AppDbContext _context;

    private const string CartCookieKey = "LaptopCart";
    private const int CartCookieDays = 30;

    public CartController(AppDbContext context)
    {
        _context = context;
    }

    private IActionResult RedirectBack()
    {
        var referer = Request.Headers.Referer.ToString();

        if (!string.IsNullOrWhiteSpace(referer))
        {
            return Redirect(referer);
        }

        return RedirectToAction("Index", "Laptop");
    }

    private int? GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (int.TryParse(userId, out int id))
        {
            return id;
        }

        return null;
    }



    private Dictionary<int, int> GetCartFromCookie()
    {
        var raw = Request.Cookies[CartCookieKey];

        if (string.IsNullOrWhiteSpace(raw))
        {
            return new Dictionary<int, int>();
        }

        var cart = new Dictionary<int, int>();
        var pairs = raw.Split('|', StringSplitOptions.RemoveEmptyEntries);

        foreach (var pair in pairs)
        {
            var parts = pair.Split(':', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length != 2)
            {
                continue;
            }

            if (int.TryParse(parts[0], out int laptopId) &&
                int.TryParse(parts[1], out int quantity) &&
                laptopId > 0 &&
                quantity > 0)
            {
                cart[laptopId] = quantity;
            }
        }

        return cart;
    }

    private void SaveCartToCookie(Dictionary<int, int> cart)
    {
        var cleanCart = cart
            .Where(x => x.Key > 0 && x.Value > 0)
            .ToDictionary(x => x.Key, x => x.Value);

        if (!cleanCart.Any())
        {
            Response.Cookies.Delete(CartCookieKey);
            return;
        }

        var raw = string.Join("|", cleanCart.Select(x => $"{x.Key}:{x.Value}"));

        Response.Cookies.Append(
            CartCookieKey,
            raw,
            new CookieOptions
            {
                Expires = DateTimeOffset.Now.AddDays(CartCookieDays),
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax
            }
        );
    }

    private int GetCookieCartCount(Dictionary<int, int> cart)
    {
        return cart.Sum(x => x.Value);
    }

    private async Task<decimal> GetCookieCartTotalAsync(Dictionary<int, int> cart)
    {
        decimal total = 0;

        foreach (var item in cart)
        {
            var laptop = await _context.Laptops
                .FirstOrDefaultAsync(l => l.LaptopId == item.Key && l.IsSelling);

            if (laptop != null)
            {
                total += laptop.Price * item.Value;
            }
        }

        return total;
    }

    private async Task<Cart> GetOrCreateUserCartAsync(int userId)
    {
        var cart = await _context.Carts
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart != null)
        {
            return cart;
        }

        cart = new Cart
        {
            UserId = userId,
            CreatedAt = DateTime.Now
        };

        _context.Carts.Add(cart);
        await _context.SaveChangesAsync();

        return cart;
    }

    private async Task<int> GetDatabaseCartCountAsync(int userId)
    {
        var cart = await _context.Carts
            .Include(c => c.CartItems)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null)
        {
            return 0;
        }

        return cart.CartItems.Sum(x => x.Quantity);
    }

    private async Task<decimal> GetDatabaseCartTotalAsync(int userId)
    {
        var cart = await _context.Carts
            .Include(c => c.CartItems)
                .ThenInclude(ci => ci.Laptop)
            .FirstOrDefaultAsync(c => c.UserId == userId);

        if (cart == null)
        {
            return 0;
        }

        return cart.CartItems
            .Where(x => x.Laptop != null && x.Laptop.IsSelling)
            .Sum(x => x.Laptop!.Price * x.Quantity);
    }


    private async Task<List<CartItemVM>> BuildCartViewModel()
    {
        var userId = GetCurrentUserId();

        if (userId.HasValue)
        {
            return await BuildCartViewModelFromDatabase(userId.Value);
        }

        return await BuildCartViewModelFromCookie();
    }

    private async Task<List<CartItemVM>> BuildCartViewModelFromCookie()
    {
        var cart = GetCartFromCookie();
        var model = new List<CartItemVM>();

        if (!cart.Any())
        {
            return model;
        }

        var validCart = new Dictionary<int, int>();

        foreach (var item in cart)
        {
            var laptopId = item.Key;
            var quantity = item.Value;

            var laptop = await _context.Laptops
                .Include(l => l.Images)
                .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

            if (laptop == null || laptop.Stock <= 0)
            {
                continue;
            }

            quantity = Math.Clamp(quantity, 1, laptop.Stock);

            validCart[laptopId] = quantity;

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

        SaveCartToCookie(validCart);

        return model;
    }

    private async Task<List<CartItemVM>> BuildCartViewModelFromDatabase(int userId)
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

        var hasChanged = false;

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

    public async Task<IActionResult> Index()
    {
        var model = await BuildCartViewModel();

        return View(model);
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int laptopId, int qty = 1)
    {
        var laptop = await _context.Laptops
            .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

        var userId = GetCurrentUserId();

        if (laptop == null)
        {
            var count = userId.HasValue
                ? await GetDatabaseCartCountAsync(userId.Value)
                : GetCookieCartCount(GetCartFromCookie());

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    type = "error",
                    message = "Không tìm thấy sản phẩm.",
                    cartCount = count
                });
            }

            TempData["Error"] = "Không tìm thấy sản phẩm.";
            return RedirectBack();
        }

        if (laptop.Stock <= 0)
        {
            var count = userId.HasValue
                ? await GetDatabaseCartCountAsync(userId.Value)
                : GetCookieCartCount(GetCartFromCookie());

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    type = "error",
                    message = "Sản phẩm hiện đã hết hàng.",
                    cartCount = count
                });
            }

            TempData["Error"] = "Sản phẩm hiện đã hết hàng.";
            return RedirectBack();
        }

        if (qty < 1)
        {
            qty = 1;
        }

        string message;
        string type;
        int cartCount;

        if (userId.HasValue)
        {
            var cart = await GetOrCreateUserCartAsync(userId.Value);

            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(x => x.CartId == cart.CartId && x.LaptopId == laptopId);

            if (cartItem == null)
            {
                cartItem = new CartItem
                {
                    CartId = cart.CartId,
                    LaptopId = laptopId,
                    Quantity = qty,
                    UnitPrice = laptop.Price,
                    AddedAt = DateTime.Now
                };

                _context.CartItems.Add(cartItem);
            }
            else
            {
                cartItem.Quantity += qty;
                cartItem.UnitPrice = laptop.Price;
            }

            if (cartItem.Quantity > laptop.Stock)
            {
                cartItem.Quantity = laptop.Stock;
                message = "Số lượng sản phẩm trong giỏ đã được giới hạn theo tồn kho hiện có.";
                type = "info";
            }
            else
            {
                message = "Đã thêm laptop vào giỏ hàng.";
                type = "success";
            }

            await _context.SaveChangesAsync();

            cartCount = await GetDatabaseCartCountAsync(userId.Value);
        }
        else
        {
            var cart = GetCartFromCookie();

            if (cart.ContainsKey(laptopId))
            {
                cart[laptopId] += qty;
            }
            else
            {
                cart[laptopId] = qty;
            }

            if (cart[laptopId] > laptop.Stock)
            {
                cart[laptopId] = laptop.Stock;
                message = "Số lượng sản phẩm trong giỏ đã được giới hạn theo tồn kho hiện có.";
                type = "info";
            }
            else
            {
                message = "Đã thêm laptop vào giỏ hàng.";
                type = "success";
            }

            SaveCartToCookie(cart);

            cartCount = GetCookieCartCount(cart);
        }

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = true,
                type,
                message,
                cartCount
            });
        }

        TempData[type == "info" ? "Info" : "Success"] = message;

        return RedirectBack();
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int laptopId, int qty)
    {
        var userId = GetCurrentUserId();

        if (userId.HasValue)
        {
            var cart = await _context.Carts
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value);

            var cartItem = cart?.CartItems.FirstOrDefault(x => x.LaptopId == laptopId);

            if (cartItem == null)
            {
                TempData["Error"] = "Sản phẩm không có trong giỏ hàng.";
                return RedirectToAction("Index");
            }

            var laptop = await _context.Laptops
                .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

            if (laptop == null || laptop.Stock <= 0)
            {
                _context.CartItems.Remove(cartItem);
                await _context.SaveChangesAsync();

                TempData["Error"] = "Sản phẩm không còn khả dụng và đã được xóa khỏi giỏ hàng.";
                return RedirectToAction("Index");
            }

            qty = Math.Clamp(qty, 1, laptop.Stock);

            cartItem.Quantity = qty;
            cartItem.UnitPrice = laptop.Price;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã cập nhật số lượng.";
            return RedirectToAction("Index");
        }

        var cookieCart = GetCartFromCookie();

        if (!cookieCart.ContainsKey(laptopId))
        {
            TempData["Error"] = "Sản phẩm không có trong giỏ hàng.";
            return RedirectToAction("Index");
        }

        var cookieLaptop = await _context.Laptops
            .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

        if (cookieLaptop == null || cookieLaptop.Stock <= 0)
        {
            cookieCart.Remove(laptopId);
            SaveCartToCookie(cookieCart);

            TempData["Error"] = "Sản phẩm không còn khả dụng và đã được xóa khỏi giỏ hàng.";
            return RedirectToAction("Index");
        }

        qty = Math.Clamp(qty, 1, cookieLaptop.Stock);

        cookieCart[laptopId] = qty;

        SaveCartToCookie(cookieCart);

        TempData["Success"] = "Đã cập nhật số lượng.";
        return RedirectToAction("Index");
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int laptopId)
    {
        var userId = GetCurrentUserId();

        bool removed;
        int cartCount;
        decimal cartTotal;

        if (userId.HasValue)
        {
            var cart = await _context.Carts
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value);

            var cartItem = cart?.CartItems.FirstOrDefault(x => x.LaptopId == laptopId);

            removed = cartItem != null;

            if (cartItem != null)
            {
                _context.CartItems.Remove(cartItem);
                await _context.SaveChangesAsync();
            }

            cartCount = await GetDatabaseCartCountAsync(userId.Value);
            cartTotal = await GetDatabaseCartTotalAsync(userId.Value);
        }
        else
        {
            var cart = GetCartFromCookie();

            removed = cart.Remove(laptopId);

            if (removed)
            {
                SaveCartToCookie(cart);
            }

            cartCount = GetCookieCartCount(cart);
            cartTotal = await GetCookieCartTotalAsync(cart);
        }

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = removed,
                type = removed ? "success" : "info",
                message = removed
                    ? "Đã xóa sản phẩm khỏi giỏ hàng."
                    : "Sản phẩm không có trong giỏ hàng.",
                laptopId,
                cartCount,
                cartTotal
            });
        }

        if (removed)
        {
            TempData["Success"] = "Đã xóa sản phẩm khỏi giỏ hàng.";
        }

        return RedirectToAction("Index");
    }


    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        var userId = GetCurrentUserId();

        if (userId.HasValue)
        {
            var cart = await _context.Carts
                .Include(c => c.CartItems)
                .FirstOrDefaultAsync(c => c.UserId == userId.Value);

            if (cart != null && cart.CartItems.Any())
            {
                _context.CartItems.RemoveRange(cart.CartItems);
                await _context.SaveChangesAsync();
            }
        }
        else
        {
            Response.Cookies.Delete(CartCookieKey);
        }

        TempData["Success"] = "Đã xóa toàn bộ giỏ hàng.";
        return RedirectToAction("Index");
    }

    private bool IsAjaxRequest()
    {
        return Request.Headers["X-Requested-With"] == "XMLHttpRequest";
    }
}