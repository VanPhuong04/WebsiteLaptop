using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebsiteLaptop.Data;
using WebsiteLaptop.Models;
using WebsiteLaptop.ViewModels;
using Microsoft.AspNetCore.Hosting;

namespace WebsiteLaptop.Controllers;

[Authorize(Roles = "admin")]
public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _environment;

    public AdminController(AppDbContext context, IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    public IActionResult Index()
    {
        return RedirectToAction("Orders");
    }



    public async Task<IActionResult> Orders(string? q, string? status, int page = 1)
    {
        const int pageSize = 10;

        if (page < 1)
        {
            page = 1;
        }

        var baseQuery = _context.Orders.AsQueryable();

        ViewBag.TotalOrders = await baseQuery.CountAsync();
        ViewBag.WaitingOrders = await baseQuery.CountAsync(o => o.Status == "Cho xac nhan");
        ViewBag.ShippingOrders = await baseQuery.CountAsync(o => o.Status == "Dang giao hang");
        ViewBag.CompletedOrders = await baseQuery.CountAsync(o => o.Status == "Da giao");

        var query = _context.Orders
            .Include(o => o.User)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
                    .ThenInclude(l => l!.Images)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var keyword = q.Trim();

            var orderKeyword = keyword
                .Replace("#DH-", "", StringComparison.OrdinalIgnoreCase)
                .Replace("DH-", "", StringComparison.OrdinalIgnoreCase)
                .Replace("#", "");

            if (int.TryParse(orderKeyword, out int orderId))
            {
                query = query.Where(o => o.OrderId == orderId);
            }
            else
            {
                query = query.Where(o =>
                    (o.User != null && o.User.FullName.Contains(keyword)) ||
                    (o.RecipientName != null && o.RecipientName.Contains(keyword)) ||
                    (o.RecipientPhone != null && o.RecipientPhone.Contains(keyword))
                );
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

    public async Task<IActionResult> OrderDetails(int id)
    {
        var order = await _context.Orders
            .Include(o => o.User)
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
                    .ThenInclude(l => l!.Images)
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int orderId, string status, string paymentStatus)
    {
        var order = await _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
            .FirstOrDefaultAsync(o => o.OrderId == orderId);

        if (order == null)
        {
            return NotFound();
        }

        var validStatuses = new[]
        {
        "Cho xac nhan",
        "Da duyet",
        "Dang xu ly",
        "Dang giao hang",
        "Da giao",
        "Da huy"
        };

        var validPaymentStatuses = new[]
        {
        "unpaid",
        "paid"
        };

        if (!validStatuses.Contains(status))
        {
            TempData["Error"] = "Trạng thái đơn hàng không hợp lệ.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        if (!validPaymentStatuses.Contains(paymentStatus))
        {
            TempData["Error"] = "Trạng thái thanh toán không hợp lệ.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        var oldStatus = order.Status;
        var oldPaymentStatus = order.PaymentStatus;


        if (oldPaymentStatus == "paid" && paymentStatus == "unpaid")
        {
            TempData["Error"] = "Đơn hàng đã thanh toán không thể chuyển về chưa thanh toán.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }


        if (oldStatus == "Da giao" && status != "Da giao")
        {
            TempData["Error"] = "Đơn hàng đã giao không thể thay đổi trạng thái đơn hàng.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }


        if (oldStatus == "Da huy")
        {
            TempData["Error"] = "Đơn hàng đã hủy nên không thể thay đổi trạng thái.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        if (status != "Da huy")
        {
            var statusOrder = new[]
            {
        "Cho xac nhan",
        "Da duyet",
        "Dang xu ly",
        "Dang giao hang",
        "Da giao"
    };

            var oldIndex = Array.IndexOf(statusOrder, oldStatus);
            var newIndex = Array.IndexOf(statusOrder, status);

            if (oldIndex >= 0 && newIndex >= 0 && newIndex < oldIndex)
            {
                TempData["Error"] = "Không thể chuyển đơn hàng về trạng thái trước đó.";
                return RedirectToAction("OrderDetails", new { id = orderId });
            }
        }

        if (status == "Da huy" && oldPaymentStatus == "paid")
        {
            TempData["Error"] = "Đơn hàng đã thanh toán nên không thể hủy.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }


        if (status == "Da huy" && paymentStatus == "paid")
        {
            TempData["Error"] = "Không thể hủy đơn hàng đã thanh toán.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        if (status == "Da huy" && oldStatus != "Cho xac nhan")
        {
            TempData["Error"] = "Chỉ đơn hàng đang chờ xác nhận mới có thể hủy.";
            return RedirectToAction("OrderDetails", new { id = orderId });
        }

        if (oldStatus != "Da huy" && status == "Da huy")
        {
            foreach (var item in order.OrderItems)
            {
                if (item.Laptop != null)
                {
                    item.Laptop.Stock += item.Quantity;
                }
            }
        }

        order.Status = status;
        order.PaymentStatus = paymentStatus;

        
        await _context.SaveChangesAsync();

        TempData["Success"] = status == "Da huy"
            ? "Đã hủy đơn hàng và hoàn lại số lượng tồn kho."
            : "Cập nhật đơn hàng thành công.";

        return RedirectToAction("OrderDetails", new { id = orderId });
    }


    public async Task<IActionResult> Revenue(DateTime? fromDate, DateTime? toDate)
    {
        var today = DateTime.Today;

        var from = fromDate?.Date ?? new DateTime(today.Year, today.Month, 1);
        var to = toDate?.Date ?? today;
        var toExclusive = to.AddDays(1);

        var revenueOrders = _context.Orders
            .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Laptop)
            .Where(o =>
                o.Status == "Da giao" &&
                o.CreatedAt >= from &&
                o.CreatedAt < toExclusive
            );

        var totalRevenue = await revenueOrders
            .Select(o => (decimal?)o.TotalAmount)
            .SumAsync() ?? 0;

        var completedOrderCount = await revenueOrders.CountAsync();

        var soldProductCount = await revenueOrders
            .SelectMany(o => o.OrderItems)
            .Select(oi => (int?)oi.Quantity)
            .SumAsync() ?? 0;

        var topProducts = await revenueOrders
            .SelectMany(o => o.OrderItems)
            .GroupBy(oi => new
            {
                oi.LaptopId,
                LaptopName = oi.Laptop != null ? oi.Laptop.Name : "Sản phẩm không còn tồn tại"
            })
            .Select(g => new AdminTopProductRevenueVM
            {
                LaptopId = g.Key.LaptopId,
                LaptopName = g.Key.LaptopName,
                SoldQuantity = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.UnitPrice * x.Quantity)
            })
            .OrderByDescending(x => x.Revenue)
            .Take(10)
            .ToListAsync();

        var model = new AdminRevenueVM
        {
            FromDate = from,
            ToDate = to,
            TotalRevenue = totalRevenue,
            CompletedOrderCount = completedOrderCount,
            SoldProductCount = soldProductCount,
            AverageOrderValue = completedOrderCount > 0
                ? totalRevenue / completedOrderCount
                : 0,
            TopProducts = topProducts
        };

        return View(model);
    }


    public async Task<IActionResult> Laptops(string? q, string? brand, string? status, int page = 1)
    {
        const int pageSize = 10;

        if (page < 1)
        {
            page = 1;
        }

        var query = _context.Laptops
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            query = query.Where(l =>
                l.Name.Contains(q) ||
                (l.BrandInfo != null && l.BrandInfo.Name.Contains(q)) ||
                (l.Cpu != null && l.Cpu.Contains(q)) ||
                (l.Ram != null && l.Ram.Contains(q)) ||
                (l.Gpu != null && l.Gpu.Contains(q))
            );
        }

        if (!string.IsNullOrWhiteSpace(brand))
        {
            query = query.Where(l => l.BrandInfo != null && l.BrandInfo.Name == brand);
        }

        if (status == "selling")
        {
            query = query.Where(l => l.IsSelling);
        }
        else if (status == "stopped")
        {
            query = query.Where(l => !l.IsSelling);
        }

        int totalItems = await query.CountAsync();
        int totalPages = (int)Math.Ceiling(totalItems / (double)pageSize);

        if (totalPages > 0 && page > totalPages)
        {
            page = totalPages;
        }

        var laptops = await query
            .OrderByDescending(l => l.LaptopId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.Q = q;
        ViewBag.Brand = brand;
        ViewBag.Status = status;

        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalItems = totalItems;
        ViewBag.TotalPages = totalPages;

        ViewBag.Brands = await _context.Brands
            .Select(b => b.Name)
            .OrderBy(b => b)
            .ToListAsync();

        return View(laptops);
    }

    [HttpGet]
    public async Task<IActionResult> CreateLaptop()
    {
        var model = new AdminLaptopVM
        {
            IsSelling = true,
            Stock = 1
        };

        await LoadBrandCategoryOptions();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLaptop(AdminLaptopVM model)
    {
        if (!ModelState.IsValid)
        {
            await LoadBrandCategoryOptions();
            return View(model);
        }

        var brand = await _context.Brands.FindAsync(model.BrandId);
        var category = await _context.Categories.FindAsync(model.CategoryId);

        if (brand == null)
        {
            ModelState.AddModelError(nameof(model.BrandId), "Hãng laptop không hợp lệ.");
        }

        if (category == null)
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục laptop không hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            await LoadBrandCategoryOptions();
            return View(model);
        }

        string? primaryImageFileName = null;

        try
        {
            primaryImageFileName = await SaveLaptopImageAsync(model.PrimaryImageFile);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError("PrimaryImageFile", ex.Message);
            await LoadBrandCategoryOptions();
            return View(model);
        }

        var laptop = new Laptop
        {
            Name = model.Name.Trim(),
            BrandId = model.BrandId,
            CategoryId = model.CategoryId,
            Price = model.Price,
            Cpu = model.Cpu,
            Ram = model.Ram,
            Storage = model.Storage,
            Gpu = model.Gpu,
            Screen = model.Screen,
            Battery = model.Battery,
            Weight = model.Weight,
            Description = model.Description,
            Stock = model.Stock,
            IsSelling = model.IsSelling
        };

        _context.Laptops.Add(laptop);
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(primaryImageFileName))
        {
            _context.LaptopImages.Add(new LaptopImage
            {
                LaptopId = laptop.LaptopId,
                url = primaryImageFileName,
                IsPrimary = true
            });

            await _context.SaveChangesAsync();
        }

        TempData["Success"] = "Thêm laptop thành công.";
        return RedirectToAction("Laptops");
    }

    [HttpGet]
    public async Task<IActionResult> EditLaptop(int id)
    {
        var laptop = await _context.Laptops
            .Include(l => l.Images)
            .Include(l => l.BrandInfo)
            .Include(l => l.CategoryInfo)
            .FirstOrDefaultAsync(l => l.LaptopId == id);

        if (laptop == null)
        {
            return NotFound();
        }

        var primaryImage = laptop.Images.FirstOrDefault(i => i.IsPrimary)?.url
                           ?? laptop.Images.FirstOrDefault()?.url;

        var model = new AdminLaptopVM
        {
            LaptopId = laptop.LaptopId,
            Name = laptop.Name,
            BrandId = laptop.BrandId,
            CategoryId = laptop.CategoryId,
            Price = laptop.Price,
            Cpu = laptop.Cpu,
            Ram = laptop.Ram,
            Storage = laptop.Storage,
            Gpu = laptop.Gpu,
            Screen = laptop.Screen,
            Battery = laptop.Battery,
            Weight = laptop.Weight,
            Description = laptop.Description,
            Stock = laptop.Stock,
            IsSelling = laptop.IsSelling,
            PrimaryImageUrl = primaryImage
        };

        await LoadLaptopImages(laptop.LaptopId);
        await LoadBrandCategoryOptions();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditLaptop(AdminLaptopVM model)
    {
        if (!ModelState.IsValid)
        {
            await LoadLaptopImages(model.LaptopId);
            await LoadBrandCategoryOptions();
            return View(model);
        }

        var laptop = await _context.Laptops
            .FirstOrDefaultAsync(l => l.LaptopId == model.LaptopId);

        if (laptop == null)
        {
            return NotFound();
        }

        var brand = await _context.Brands.FindAsync(model.BrandId);
        var category = await _context.Categories.FindAsync(model.CategoryId);

        if (brand == null)
        {
            ModelState.AddModelError(nameof(model.BrandId), "Hãng laptop không hợp lệ.");
        }

        if (category == null)
        {
            ModelState.AddModelError(nameof(model.CategoryId), "Danh mục laptop không hợp lệ.");
        }

        if (!ModelState.IsValid)
        {
            await LoadLaptopImages(model.LaptopId);
            await LoadBrandCategoryOptions();
            return View(model);
        }

        laptop.Name = model.Name.Trim();
        laptop.BrandId = model.BrandId;
        laptop.CategoryId = model.CategoryId;
        laptop.Price = model.Price;
        laptop.Cpu = model.Cpu;
        laptop.Ram = model.Ram;
        laptop.Storage = model.Storage;
        laptop.Gpu = model.Gpu;
        laptop.Screen = model.Screen;
        laptop.Battery = model.Battery;
        laptop.Weight = model.Weight;
        laptop.Description = model.Description;
        laptop.Stock = model.Stock;
        laptop.IsSelling = model.IsSelling;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Cập nhật laptop thành công.";
        return RedirectToAction("EditLaptop", new { id = laptop.LaptopId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSelling(int id)
    {
        var laptop = await _context.Laptops.FindAsync(id);

        if (laptop == null)
        {
            return NotFound();
        }

        laptop.IsSelling = !laptop.IsSelling;

        await _context.SaveChangesAsync();

        TempData["Success"] = laptop.IsSelling
            ? "Laptop đã được mở bán lại."
            : "Laptop đã được chuyển sang ngừng bán.";

        return RedirectToAction("Laptops");
    }



    private async Task LoadLaptopImages(int laptopId)
    {
        ViewBag.LaptopImages = await _context.LaptopImages
            .Where(i => i.LaptopId == laptopId)
            .OrderByDescending(i => i.IsPrimary)
            .ThenBy(i => i.ImageId)
            .ToListAsync();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddLaptopImage(int laptopId, IFormFile? imageFile)
    {
        if (imageFile == null || imageFile.Length == 0)
        {
            TempData["Error"] = "Vui lòng chọn file ảnh.";
            return RedirectToAction("EditLaptop", new { id = laptopId });
        }

        var laptopExists = await _context.Laptops
            .AnyAsync(l => l.LaptopId == laptopId);

        if (!laptopExists)
        {
            return NotFound();
        }

        string? fileName;

        try
        {
            fileName = await SaveLaptopImageAsync(imageFile);
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction("EditLaptop", new { id = laptopId });
        }

        if (string.IsNullOrWhiteSpace(fileName))
        {
            TempData["Error"] = "Không thể lưu ảnh.";
            return RedirectToAction("EditLaptop", new { id = laptopId });
        }

        bool hasImage = await _context.LaptopImages
            .AnyAsync(i => i.LaptopId == laptopId);

        _context.LaptopImages.Add(new LaptopImage
        {
            LaptopId = laptopId,
            url = fileName,
            IsPrimary = !hasImage
        });

        await _context.SaveChangesAsync();

        TempData["Success"] = "Đã thêm ảnh cho laptop.";
        return RedirectToAction("EditLaptop", new { id = laptopId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetPrimaryImage(int imageId)
    {
        var selectedImage = await _context.LaptopImages
            .FirstOrDefaultAsync(i => i.ImageId == imageId);

        if (selectedImage == null)
        {
            return NotFound();
        }

        var images = await _context.LaptopImages
            .Where(i => i.LaptopId == selectedImage.LaptopId)
            .ToListAsync();

        foreach (var img in images)
        {
            img.IsPrimary = img.ImageId == imageId;
        }

        await _context.SaveChangesAsync();

        TempData["Success"] = "Đã đặt ảnh chính cho laptop.";
        return RedirectToAction("EditLaptop", new { id = selectedImage.LaptopId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLaptopImage(int imageId)
    {
        var image = await _context.LaptopImages
            .FirstOrDefaultAsync(i => i.ImageId == imageId);

        if (image == null)
        {
            return NotFound();
        }

        int laptopId = image.LaptopId;
        bool wasPrimary = image.IsPrimary;

        _context.LaptopImages.Remove(image);
        await _context.SaveChangesAsync();


        if (wasPrimary)
        {
            var nextImage = await _context.LaptopImages
                .Where(i => i.LaptopId == laptopId)
                .OrderBy(i => i.ImageId)
                .FirstOrDefaultAsync();

            if (nextImage != null)
            {
                nextImage.IsPrimary = true;
                await _context.SaveChangesAsync();
            }
        }

        TempData["Success"] = "Đã xóa ảnh khỏi laptop.";
        return RedirectToAction("EditLaptop", new { id = laptopId });
    }

    private async Task<string?> SaveLaptopImageAsync(IFormFile? imageFile)
    {
        if (imageFile == null || imageFile.Length == 0)
        {
            return null;
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var extension = Path.GetExtension(imageFile.FileName).ToLowerInvariant();

        if (!allowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("Chỉ cho phép upload ảnh .jpg, .jpeg, .png hoặc .webp.");
        }

        const long maxFileSize = 5 * 1024 * 1024;

        if (imageFile.Length > maxFileSize)
        {
            throw new InvalidOperationException("Dung lượng ảnh không được vượt quá 5MB.");
        }

        var uploadsFolder = Path.Combine(_environment.WebRootPath, "images", "laptops");

        if (!Directory.Exists(uploadsFolder))
        {
            Directory.CreateDirectory(uploadsFolder);
        }

        var fileName = $"{Guid.NewGuid():N}{extension}";
        var filePath = Path.Combine(uploadsFolder, fileName);

        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await imageFile.CopyToAsync(stream);
        }

        return fileName;
    }

    private async Task LoadBrandCategoryOptions()
    {
        ViewBag.Brands = await _context.Brands
            .OrderBy(b => b.Name)
            .ToListAsync();

        ViewBag.Categories = await _context.Categories
            .OrderBy(c => c.Name)
            .ToListAsync();
    }
}