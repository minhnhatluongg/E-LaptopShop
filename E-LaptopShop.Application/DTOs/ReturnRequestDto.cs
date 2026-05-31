namespace E_LaptopShop.Application.DTOs
{
    /// <summary>Phiếu yêu cầu hoàn trả — trả về phía client.</summary>
    public class ReturnRequestDto
    {
        public int      Id            { get; set; }
        public int      OrderId       { get; set; }
        public string   OrderNumber   { get; set; } = null!;
        public int?     OrderItemId   { get; set; }
        public string?  ProductName   { get; set; }
        public int?     UserId        { get; set; }
        public string?  UserFullName  { get; set; }
        public string   Reason        { get; set; } = null!;
        public string   Status        { get; set; } = null!;  // Pending | Approved | Rejected | Refunded
        public string   StatusLabel   { get; set; } = null!;
        public DateTime RequestedAt   { get; set; }
        public DateTime? ResolvedAt   { get; set; }
        public string?  ResolvedBy    { get; set; }
        public string?  Notes         { get; set; }
    }
}
