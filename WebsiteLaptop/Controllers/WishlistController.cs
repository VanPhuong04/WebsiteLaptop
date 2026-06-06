using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;



namespace WebsiteLaptop.Controllers;

[Authorize(Roles = "user")]
public class WishlistController : Controller
{
    private readonly AppDbContext _context;

    public WishlistController(AppDbContext context)
    {
        _context = context;
    }

    private int GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.Parse(userId!);
    }

    public async Task<IActionResult> Index()
    {
        int userId = GetCurrentUserId();

        var wishlists = await _context.Wishlists
            .Include(w => w.Laptop)
                .ThenInclude(l => l.Images)
            .Include(w => w.Laptop)
                .ThenInclude(l => l.BrandInfo)
            .Include(w => w.Laptop)
                .ThenInclude(l => l.CategoryInfo)
            .Where(w => w.UserId == userId)
            .OrderByDescending(w => w.CreatedAt)
            .ToListAsync();

        return View(wishlists);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int laptopId)
    {
        int userId = GetCurrentUserId();

        var laptopExists = await _context.Laptops
            .AnyAsync(l => l.LaptopId == laptopId && l.IsSelling);

        if (!laptopExists)
        {
            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = false,
                    type = "error",
                    message = "Không tìm thấy sản phẩm."
                });
            }

            return NotFound();
        }

        var existed = await _context.Wishlists
            .AnyAsync(w => w.UserId == userId && w.LaptopId == laptopId);

        if (!existed)
        {
            var wishlist = new Wishlist
            {
                UserId = userId,
                LaptopId = laptopId,
                CreatedAt = DateTime.Now
            };

            _context.Wishlists.Add(wishlist);
            await _context.SaveChangesAsync();
            int wishlistCount = await _context.Wishlists.CountAsync(w => w.UserId == userId);

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = true,
                    type = "success",
                    message = "Đã thêm vào danh sách yêu thích.",
                    laptopId,
                    wishlistCount
                });
            }

            TempData["Success"] = "Đã thêm vào danh sách yêu thích.";
        }
        else
        {
            if (IsAjaxRequest())
            {
                int wishlistCount = await _context.Wishlists.CountAsync(w => w.UserId == userId);

                return Json(new
                {
                    success = false,
                    type = "info",
                    message = "Sản phẩm đã có trong danh sách yêu thích.",
                    laptopId,
                    wishlistCount
                });
            }

            TempData["Success"] = "Sản phẩm đã có trong danh sách yêu thích.";
        }
        

        return RedirectBack();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int laptopId, int? wishlistId = null)
    {
        int userId = GetCurrentUserId();

        Wishlist? wishlist = null;

        if (wishlistId.HasValue && wishlistId.Value > 0)
        {
            wishlist = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.WishlistId == wishlistId.Value && w.UserId == userId);
        }

        if (wishlist == null && laptopId > 0)
        {
            wishlist = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.LaptopId == laptopId);
        }

        bool removed = false;
        int removedLaptopId = laptopId;
        int removedWishlistId = wishlistId ?? 0;

        if (wishlist != null)
        {
            removed = true;
            removedLaptopId = wishlist.LaptopId;
            removedWishlistId = wishlist.WishlistId;

            _context.Wishlists.Remove(wishlist);
            await _context.SaveChangesAsync();
        }

        int wishlistCount = await _context.Wishlists
            .CountAsync(w => w.UserId == userId);

        if (IsAjaxRequest())
        {
            return Json(new
            {
                success = removed,
                type = removed ? "success" : "info",
                message = removed
                    ? "Đã xóa khỏi danh sách yêu thích."
                    : "Sản phẩm không có trong danh sách yêu thích.",
                laptopId = removedLaptopId,
                wishlistId = removedWishlistId,
                wishlistCount
            });
        }

        if (removed)
        {
            TempData["Success"] = "Đã xóa khỏi danh sách yêu thích.";
        }

        return RedirectBack();
    }

    private IActionResult RedirectBack()
    {
        var referer = Request.Headers["Referer"].ToString();

        if (!string.IsNullOrEmpty(referer))
        {
            return Redirect(referer);
        }

        return RedirectToAction("Index");
    }

    private bool IsAjaxRequest()
    {
        return Request.Headers["X-Requested-With"] == "XMLHttpRequest";
    }
}
