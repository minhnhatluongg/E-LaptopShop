namespace E_LaptopShop.Application.DTOs
{
    public class ShowroomDto
    {
        public int     Id           { get; set; }
        public string  Name         { get; set; } = null!;
        public string  Address      { get; set; } = null!;
        public string? Phone        { get; set; }
        public string? Email        { get; set; }
        public string? OpeningHours { get; set; }
        public string? MapEmbedUrl  { get; set; }
        public bool    IsActive     { get; set; }
        public int     DisplayOrder { get; set; }
        /// <summary>Open | Closed | Maintenance</summary>
        public string  Status       { get; set; } = "Open";
    }

    public class UpsertShowroomDto
    {
        public string  Name         { get; set; } = null!;
        public string  Address      { get; set; } = null!;
        public string? Phone        { get; set; }
        public string? Email        { get; set; }
        public string? OpeningHours { get; set; }
        public string? MapEmbedUrl  { get; set; }
        public bool    IsActive     { get; set; } = true;
        public int     DisplayOrder { get; set; } = 0;
        /// <summary>Open | Closed | Maintenance</summary>
        public string  Status       { get; set; } = "Open";
    }
}
