using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;

namespace WebsiteLaptop.Controllers;

public class CompareController : Controller
{
    private readonly AppDbContext _context;

    private const int MaxCompareItems = 3;
    private const string CompareSessionKey = "CompareLaptopIds";

    public CompareController(AppDbContext context)
    {
        _context = context;
    }

    private IActionResult RedirectBack()
    {
        var referer = Request.Headers.Referer.ToString();

        if (!string.IsNullOrEmpty(referer))
        {
            return Redirect(referer);
        }

        return RedirectToAction("Index", "Laptop");
    }

    private bool IsAjaxRequest()
    {
        return Request.Headers["X-Requested-With"] == "XMLHttpRequest";
    }

    private List<int> GetCompareIds()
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

    private void SaveCompareIds(List<int> ids)
    {
        var cleanIds = ids
            .Distinct()
            .Take(MaxCompareItems)
            .ToList();

        if (!cleanIds.Any())
        {
            HttpContext.Session.Remove(CompareSessionKey);
            return;
        }

        HttpContext.Session.SetString(CompareSessionKey, string.Join(",", cleanIds));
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

    private async Task<List<Laptop>> GetCompareLaptopsAsync()
    {
        var compareIds = GetCompareIds();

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

        var validIds = laptops.Select(l => l.LaptopId).ToList();

        if (validIds.Count != compareIds.Count)
        {
            SaveCompareIds(validIds);
        }

        return laptops;
    }

    private async Task<IActionResult> CompareJson(bool success, string message, string type = "success")
    {
        var laptops = await GetCompareLaptopsAsync();

        return Json(new
        {
            success,
            message,
            type,
            selectedCount = laptops.Count,
            maxCompare = MaxCompareItems,
            canCompare = laptops.Count >= 2,
            items = laptops.Select(l => new
            {
                laptopId = l.LaptopId,
                name = l.Name,
                image = GetImage(l)
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int laptopId)
    {
        var laptopExists = await _context.Laptops
            .AnyAsync(l => l.LaptopId == laptopId && l.IsSelling);

        if (!laptopExists)
        {
            if (IsAjaxRequest())
            {
                return await CompareJson(false, "Không tìm thấy sản phẩm.", "error");
            }

            TempData["Error"] = "Không tìm thấy sản phẩm.";
            return RedirectBack();
        }

        var compareIds = GetCompareIds();

        if (compareIds.Contains(laptopId))
        {
            if (IsAjaxRequest())
            {
                return await CompareJson(false, "Sản phẩm này đã có trong danh sách so sánh.", "info");
            }

            TempData["Info"] = "Sản phẩm này đã có trong danh sách so sánh.";
            return RedirectBack();
        }

        if (compareIds.Count >= MaxCompareItems)
        {
            if (IsAjaxRequest())
            {
                return await CompareJson(false, "Bạn chỉ có thể chọn tối đa 3 laptop để so sánh.", "error");
            }

            TempData["Error"] = "Bạn chỉ có thể chọn tối đa 3 laptop để so sánh.";
            return RedirectBack();
        }

        compareIds.Add(laptopId);
        SaveCompareIds(compareIds);

        if (IsAjaxRequest())
        {
            return await CompareJson(true, "Đã thêm sản phẩm vào danh sách so sánh.", "success");
        }

        TempData["Success"] = "Đã thêm sản phẩm vào danh sách so sánh.";
        return RedirectBack();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int laptopId)
    {
        var compareIds = GetCompareIds();

        if (compareIds.Remove(laptopId))
        {
            SaveCompareIds(compareIds);

            if (IsAjaxRequest())
            {
                return await CompareJson(true, "Đã xóa sản phẩm khỏi danh sách so sánh.", "success");
            }

            TempData["Success"] = "Đã xóa sản phẩm khỏi danh sách so sánh.";
            return RedirectBack();
        }

        if (IsAjaxRequest())
        {
            return await CompareJson(false, "Sản phẩm không có trong danh sách so sánh.", "info");
        }

        return RedirectBack();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        HttpContext.Session.Remove(CompareSessionKey);

        if (IsAjaxRequest())
        {
            return await CompareJson(true, "Đã xóa danh sách so sánh.", "success");
        }

        TempData["Success"] = "Đã xóa danh sách so sánh.";
        return RedirectToAction("Index", "Laptop");
    }

    public async Task<IActionResult> Index()
    {
        var laptops = await GetCompareLaptopsAsync();

        if (laptops.Count < 2)
        {
            TempData["Error"] = "Bạn cần chọn ít nhất 2 sản phẩm để so sánh.";
        }

        return View(laptops);
    }
}