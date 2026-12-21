namespace E_LaptopShop.Domain.Constants
{
    /// <summary>Mã nhóm hàng ổn định — dùng trong URL, API và script. Không đổi sau khi đã phát hành.</summary>
    public static class ProductGroupCodes
    {
        public const string Laptop = "laptop";
        public const string Pc = "pc";
        public const string GamingChair = "ghe-gaming";
        public const string Mouse = "chuot";
        public const string Keyboard = "ban-phim";

        /// <summary>Nhóm mặc định cho danh mục/sản phẩm chưa gán nhóm và cho các màn hình cũ chỉ hiểu laptop.</summary>
        public const string Default = Laptop;

        /// <summary>Giá trị đặc biệt của tham số group: không giới hạn nhóm.</summary>
        public const string All = "all";
    }

    /// <summary>Kiểu dữ liệu của thuộc tính sản phẩm.</summary>
    public static class AttributeDataTypes
    {
        public const string Text = "Text";
        public const string Number = "Number";
        public const string Boolean = "Boolean";
        /// <summary>Một giá trị trong danh sách ProductAttributeValues.</summary>
        public const string Option = "Option";
        /// <summary>Nhiều giá trị trong danh sách ProductAttributeValues.</summary>
        public const string MultiOption = "MultiOption";

        public static readonly string[] All = { Text, Number, Boolean, Option, MultiOption };

        public static bool UsesValueList(string? type) => type == Option || type == MultiOption;
    }
}
