using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.ViewModels;
namespace WebsiteLaptop.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _context;
    private readonly PasswordHasher<User> _passwordHasher;
    private const string CartCookieKey = "LaptopCart";

    public AccountController(AppDbContext context)
    {
        _context = context;
        _passwordHasher = new PasswordHasher<User>();
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterVM model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var emailExists = await _context.Users
            .AnyAsync(u => u.Email == model.Email);

        if (emailExists)
        {
            ModelState.AddModelError("Email", "Email này đã được sử dụng");
            return View(model);
        }

        var user = new User
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            Address = model.Address,
            Role = "user",
            CreatedAt = DateTime.Now
        };

        user.Password = _passwordHasher.HashPassword(user, model.Password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Đăng ký thành công. Vui lòng đăng nhập.";
        return RedirectToAction("Login");
    }

    [HttpGet]
    public IActionResult Login()
    {
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginVM model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email == model.Email);

        if (user == null)
        {
            ModelState.AddModelError("", "Email hoặc mật khẩu không đúng");
            return View(model);
        }

        var result = _passwordHasher.VerifyHashedPassword(
            user,
            user.Password,
            model.Password
        );

        if (result == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError("", "Email hoặc mật khẩu không đúng");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal
        );


        if (user.Role == "user")
        {
            await MergeCookieCartToDatabaseAsync(user.UserId);
        }

        if (user.Role == "admin")
        {
            return RedirectToAction("Orders", "Admin");
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    [Authorize(Roles = "user")]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return RedirectToAction("Login");
        }

        var user = await _context.Users.FindAsync(int.Parse(userId));

        if (user == null)
        {
            return NotFound();
        }

        var model = new ProfileVM
        {
            Email = user.Email,
            FullName = user.FullName,
            Phone = user.Phone,
            Address = user.Address
        };

        return View(model);
    }

    [Authorize(Roles = "user")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(ProfileVM model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return RedirectToAction("Login");
        }

        var user = await _context.Users.FindAsync(int.Parse(userId));

        if (user == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            model.Email = user.Email;
            return View(model);
        }

        user.FullName = model.FullName.Trim();
        user.Phone = model.Phone;
        user.Address = model.Address;

        await _context.SaveChangesAsync();

        var claims = new List<Claim>
    {
        new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
        new Claim(ClaimTypes.Name, user.FullName),
        new Claim(ClaimTypes.Email, user.Email),
        new Claim(ClaimTypes.Role, user.Role)
    };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal
        );

        TempData["Success"] = "Cập nhật thông tin cá nhân thành công.";
        return RedirectToAction("Profile");
    }

    [Authorize(Roles = "user")]
    [HttpGet]
    public IActionResult ChangePassword()
    {
        return View(new ChangePasswordVM());
    }

    [Authorize(Roles = "user")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVM model)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(userId))
        {
            return RedirectToAction("Login");
        }

        var user = await _context.Users.FindAsync(int.Parse(userId));

        if (user == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var passwordResult = _passwordHasher.VerifyHashedPassword(
            user,
            user.Password,
            model.CurrentPassword
        );

        if (passwordResult == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "Mật khẩu hiện tại không đúng.");
            return View(model);
        }

        if (model.CurrentPassword == model.NewPassword)
        {
            ModelState.AddModelError(nameof(model.NewPassword), "Mật khẩu mới không được trùng với mật khẩu hiện tại.");
            return View(model);
        }

        user.Password = _passwordHasher.HashPassword(user, model.NewPassword);

        await _context.SaveChangesAsync();

        TempData["Success"] = "Đổi mật khẩu thành công.";

        return RedirectToAction("Profile");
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

    private async Task MergeCookieCartToDatabaseAsync(int userId)
    {
        var cookieCart = GetCartFromCookie();

        if (!cookieCart.Any())
        {
            return;
        }

        var userCart = await GetOrCreateUserCartAsync(userId);

        foreach (var item in cookieCart)
        {
            var laptopId = item.Key;
            var quantity = item.Value;

            var laptop = await _context.Laptops
                .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

            if (laptop == null || laptop.Stock <= 0)
            {
                continue;
            }

            quantity = Math.Clamp(quantity, 1, laptop.Stock);

            var cartItem = await _context.CartItems
                .FirstOrDefaultAsync(ci =>
                    ci.CartId == userCart.CartId &&
                    ci.LaptopId == laptopId);

            if (cartItem == null)
            {
                _context.CartItems.Add(new CartItem
                {
                    CartId = userCart.CartId,
                    LaptopId = laptopId,
                    Quantity = quantity,
                    UnitPrice = laptop.Price,
                    AddedAt = DateTime.Now
                });
            }
            else
            {
                cartItem.Quantity += quantity;

                if (cartItem.Quantity > laptop.Stock)
                {
                    cartItem.Quantity = laptop.Stock;
                }

                cartItem.UnitPrice = laptop.Price;
            }
        }

        await _context.SaveChangesAsync();

        Response.Cookies.Delete(CartCookieKey);
    }
}