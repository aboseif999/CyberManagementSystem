using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>Point of Sale (FR-21): sell snacks and drinks and add them to the session's bill. Also stock handling.</summary>
public class PosService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public PosService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    public Task<List<Product>> GetProductsAsync() => _db.Products.AsNoTracking().OrderBy(p => p.Name).ToListAsync();

    /// <summary>Adds a product to a session's bill and lowers stock. Allowed until the session is paid.</summary>
    public async Task<OrderItem> AddItemAsync(int sessionId, int productId, int quantity, int userId)
    {
        if (quantity <= 0) throw new BusinessRuleException("Quantity must be at least 1.");
        var session = await _db.Sessions.Include(s => s.Payment).Include(s => s.OrderItems)
                          .FirstOrDefaultAsync(s => s.SessionId == sessionId)
                      ?? throw new BusinessRuleException("Session not found.");
        if (session.Payment != null) throw new BusinessRuleException("The session is already paid.");
        var product = await _db.Products.FindAsync(productId) ?? throw new BusinessRuleException("Product not found.");
        if (product.Stock < quantity) throw new BusinessRuleException($"Only {product.Stock} x {product.Name} left in stock.");

        product.UpdateStock(-quantity);
        // Same product and same price: increase the existing line instead of adding a duplicate.
        var line = session.OrderItems.FirstOrDefault(i => i.ProductId == productId && i.UnitPrice == product.Price);
        if (line != null) line.Quantity += quantity;
        else
        {
            line = new OrderItem { SessionId = sessionId, ProductId = productId, Quantity = quantity, UnitPrice = product.Price };
            _db.OrderItems.Add(line);
        }
        await _db.SaveChangesAsync();
        _audit.Log("POS_SALE", userId, $"session={sessionId} product={product.Name} qty={quantity}");
        return line;
    }

    /// <summary>Removes a line (mistake) and puts the stock back.</summary>
    public async Task RemoveItemAsync(int itemId, int userId)
    {
        var item = await _db.OrderItems.Include(i => i.Session).ThenInclude(s => s!.Payment).Include(i => i.Product)
                       .FirstOrDefaultAsync(i => i.ItemId == itemId) ?? throw new BusinessRuleException("Item not found.");
        if (item.Session!.Payment != null) throw new BusinessRuleException("The session is already paid.");
        item.Product!.UpdateStock(item.Quantity);
        _db.OrderItems.Remove(item);
        await _db.SaveChangesAsync();
        _audit.Log("POS_REMOVE", userId, $"session={item.SessionId} product={item.Product.Name} qty={item.Quantity}");
    }

    // ----- Product catalogue (admin / stock) -----
    public async Task SaveProductAsync(Product p)
    {
        if (p.ProductId == 0) _db.Products.Add(p); else _db.Products.Update(p);
        await _db.SaveChangesAsync();
    }
}
