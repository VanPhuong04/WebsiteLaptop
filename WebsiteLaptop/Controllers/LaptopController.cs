using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.ViewModels;
using Microsoft.AspNetCore.Http;

namespace WebsiteLaptop.Controllers;


public class LaptopController : Controller
{
    private readonly AppDbContext _context;
    private const int MaxCompareItems = 3;
    private const string CompareSessionKey = "CompareLaptopIds";

    public LaptopController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(laptopFilterVM f)
    {
        var query = _context.Laptops
            .Where(l => l.IsSelling)
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .AsQueryable();


        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            query = query.Where(l =>
                l.Name.Contains(f.Q) ||
                (l.BrandInfo != null && l.BrandInfo.Name.Contains(f.Q)) ||
                (l.Description != null && l.Description.Contains(f.Q)));
        }

        if (!string.IsNullOrWhiteSpace(f.Brand))
        {
            query = query.Where(l => l.BrandInfo != null && l.BrandInfo.Name == f.Brand);
        }

        if (!string.IsNullOrWhiteSpace(f.Category))
        {
            query = query.Where(l => l.CategoryInfo != null && l.CategoryInfo.Name == f.Category);
        }

        if (!string.IsNullOrWhiteSpace(f.Ram))
            query = query.Where(l => l.Ram != null && l.Ram.Contains(f.Ram));

        if (!string.IsNullOrWhiteSpace(f.Cpu))
            query = query.Where(l => l.Cpu != null && l.Cpu.Contains(f.Cpu));


        if (!string.IsNullOrWhiteSpace(f.Gpu))
            query = query.Where(l => l.Gpu != null && l.Gpu.Contains(f.Gpu));

        if (!string.IsNullOrWhiteSpace(f.Storage))
            query = query.Where(l => l.Storage != null && l.Storage.Contains(f.Storage));

        if (!string.IsNullOrWhiteSpace(f.Battery))
            query = query.Where(l => l.Battery != null && l.Battery.Contains(f.Battery));

        if (f.MinPrice.HasValue)
            query = query.Where(l => l.Price >= f.MinPrice.Value);
        if (f.MaxPrice.HasValue)
            query = query.Where(l => l.Price <= f.MaxPrice.Value);

        query = f.Sort switch
        {
            "price_asc" => query.OrderBy(l => l.Price),
            "price_desc" => query.OrderByDescending(l => l.Price),
            "name" => query.OrderBy(l => l.Name),
            _ => query.OrderByDescending(l => l.LaptopId) 
        };


        const int pageSize = 12;
        int total = await query.CountAsync();
        var laptops = await query
            .Skip((f.Page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();


        ViewBag.Brands = await _context.Brands
            .Select(b => b.Name)
            .OrderBy(b => b)
            .ToListAsync();

        ViewBag.Categories = await _context.Categories
            .Select(c => c.Name)
            .OrderBy(c => c)
            .ToListAsync();

        ViewBag.Filter = f;
        ViewBag.TotalPages = (int)Math.Ceiling(total / (double)pageSize);
        await LoadCompareItems();
        return View(laptops);
    }


    public async Task<IActionResult> Details(int id)
    {
        var laptop = await _context.Laptops
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .FirstOrDefaultAsync(l => l.LaptopId == id);

        if (laptop == null) return NotFound();


        ViewBag.Reviews = await _context.Reviews
            .Where(r => r.LaptopId == id)
            .Include(r => r.User)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();


        ViewBag.AvgRating = await _context.Reviews
            .Where(r => r.LaptopId == id)
            .Select(r => (double?)r.Rating)
            .AverageAsync() ?? 0;

        if (User.Identity?.IsAuthenticated == true && User.IsInRole("user"))
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!string.IsNullOrEmpty(userIdClaim))
            {
                int userId = int.Parse(userIdClaim);

                ViewBag.MyReview = await _context.Reviews
                    .FirstOrDefaultAsync(r => r.LaptopId == id && r.UserId == userId);
            }
        }

        ViewBag.Related = await _context.Laptops
            .Where(l => l.BrandId == laptop.BrandId && l.LaptopId != id && l.IsSelling)
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .Take(4)
            .ToListAsync();
        await LoadCompareItems();
        return View(laptop);
    }

    private async Task LoadCompareItems()
    {
        var compareIds = GetCompareIdsFromSession();

        if (!compareIds.Any())
        {
            ViewBag.CompareItems = new List<Laptop>();
            return;
        }

        var laptops = new List<Laptop>();

        foreach (var laptopId in compareIds)
        {
            var laptop = await _context.Laptops
                .Include(l => l.Images)
                .Include(l => l.BrandInfo)
                .Include(l => l.CategoryInfo)
                .FirstOrDefaultAsync(l => l.LaptopId == laptopId && l.IsSelling);

            if (laptop != null)
            {
                laptops.Add(laptop);
            }
        }

        ViewBag.CompareItems = laptops;
    }

    private List<int> GetCompareIdsFromSession()
    {
        var raw = HttpContext.Session.GetString(CompareSessionKey);

        if (string.IsNullOrWhiteSpace(raw))
        {
            return new List<int>();
        }

        var ids = new List<int>();

        foreach (var item in raw.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(item, out int id))
            {
                ids.Add(id);
            }
        }

        return ids.Distinct().Take(MaxCompareItems).ToList();
    }
}
