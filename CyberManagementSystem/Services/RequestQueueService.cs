namespace CyberManagementSystem.Services;

public record ItemRequest(int Id, int SessionId, string CustomerName, string DeviceName, int ProductId, string ProductName, int Quantity, DateTime At);
public record SupportRequest(int Id, int? SessionId, string CustomerName, string DeviceName, string Message, DateTime At);

/// <summary>
/// Holds customer requests (FR-16 items, FR-18 support) until staff handle them.
/// The ERD has no table for requests, so they live in memory (singleton service).
/// Trade-off (documented in README): pending requests are lost if the server restarts.
/// </summary>
public class RequestQueueService
{
    private readonly object _gate = new();
    private readonly List<ItemRequest> _items = new();
    private readonly List<SupportRequest> _support = new();
    private int _nextId = 1;

    public void AddItemRequest(int sessionId, string customer, string device, int productId, string product, int qty)
    {
        lock (_gate) _items.Add(new ItemRequest(_nextId++, sessionId, customer, device, productId, product, qty, DateTime.UtcNow));
    }

    public void AddSupportRequest(int? sessionId, string customer, string device, string message)
    {
        lock (_gate) _support.Add(new SupportRequest(_nextId++, sessionId, customer, device, message, DateTime.UtcNow));
    }

    public List<ItemRequest> PendingItems() { lock (_gate) return _items.ToList(); }
    public List<SupportRequest> PendingSupport() { lock (_gate) return _support.ToList(); }

    /// <summary>Removes and returns an item request (when staff approve or reject it).</summary>
    public ItemRequest? TakeItem(int id)
    {
        lock (_gate)
        {
            var r = _items.FirstOrDefault(x => x.Id == id);
            if (r != null) _items.Remove(r);
            return r;
        }
    }

    public void ResolveSupport(int id) { lock (_gate) _support.RemoveAll(x => x.Id == id); }
}
