namespace E_LaptopShop.Application.DTOs
{
    public class WarrantyDto
    {
        public int      Id             { get; set; }
        public string   WarrantyCode   { get; set; } = null!;
        public string   ProductName    { get; set; } = null!;
        public string?  SerialNumber   { get; set; }
        public string   OrderNumber    { get; set; } = null!;
        public DateTime PurchaseDate   { get; set; }
        public DateTime StartDate      { get; set; }
        public DateTime EndDate        { get; set; }
        public int      WarrantyMonths { get; set; }
        public string   Status         { get; set; } = null!;
        public string   StatusLabel    { get; set; } = null!;
        public bool     IsExpired      { get; set; }
        public int      RemainingDays  { get; set; }
    }
}
