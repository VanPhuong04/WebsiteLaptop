using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;

namespace WebsiteLaptop.Controllers;

[Authorize(Roles = "user")]
public class ReviewController : Controller
{
    private readonly AppDbContext _context;

    public ReviewController(AppDbContext context)
    {
        _context = context;
    }

    private int GetCurrentUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.Parse(userId!);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int laptopId, byte rating, string? comment)
    {
        int userId = GetCurrentUserId();

        var laptop = await _context.Laptops
            .FirstOrDefaultAsync(l => l.LaptopId == laptopId);

        if (laptop == null)
        {
            TempData["Error"] = "Không tìm thấy sản phẩm.";
            return RedirectToAction("Index", "Laptop");
        }

        if (rating < 1 || rating > 5)
        {
            TempData["Error"] = "Số sao đánh giá không hợp lệ.";
            return RedirectToAction("Details", "Laptop", new { id = laptopId });
        }

        var existingReview = await _context.Reviews
            .FirstOrDefaultAsync(r => r.LaptopId == laptopId && r.UserId == userId);

        if (existingReview == null)
        {
            var review = new Review
            {
                LaptopId = laptopId,
                UserId = userId,
                Rating = rating,
                Comment = comment,
                CreatedAt = DateTime.Now
            };

            _context.Reviews.Add(review);
            TempData["Success"] = "Đã gửi đánh giá sản phẩm.";
        }
        else
        {
            existingReview.Rating = rating;
            existingReview.Comment = comment;
            existingReview.CreatedAt = DateTime.Now;

            TempData["Success"] = "Đã cập nhật đánh giá sản phẩm.";
        }

        await _context.SaveChangesAsync();

        return RedirectToAction("Details", "Laptop", new { id = laptopId });
    }
}