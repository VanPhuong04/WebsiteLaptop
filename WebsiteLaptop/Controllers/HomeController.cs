using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;

namespace WebsiteLaptop.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;
    private const int MaxCompareItems = 3;
    private const string CompareSessionKey = "CompareLaptopIds";

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        ViewBag.Featured = await _context.Laptops
            .Where(l => l.IsSelling)
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .OrderByDescending(l => l.Stock)
            .Take(8)
            .ToListAsync();

        ViewBag.Newest = await _context.Laptops
            .Where(l => l.IsSelling)
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .OrderByDescending(l => l.LaptopId)
            .Take(8)
            .ToListAsync();
        await LoadCompareItems();
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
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
