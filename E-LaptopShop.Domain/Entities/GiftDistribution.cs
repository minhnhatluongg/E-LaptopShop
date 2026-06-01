using System;

namespace E_LaptopShop.Domain.Entities
{
    public class GiftDistribution
    {
        public int      Id            { get; set; }
        public int      GiftId        { get; set; }
        public int?     OrderId       { get; set; }
        public int      Quantity      { get; set; } = 1;
        public DateTime DistributedAt { get; set; } = DateTime.UtcNow;

        public virtual Gift?  Gift  { get; set; }
        public virtual Order? Order { get; set; }
    }
}
