# Thiết kế: cửa hàng đa ngành hàng (laptop, PC, ghế, chuột, bàn phím)

Tài liệu này là hợp đồng chung cho code, script và kiểm thử. Mọi thay đổi đều **cộng thêm**: không đổi ID, slug, endpoint, envelope `ApiResponse`, `PagedResult` hay quyền hiện có.

## 1. Nguồn sự thật

| Dữ liệu | Nguồn | Bản sao (chỉ để tương thích, cập nhật cùng transaction) |
|---|---|---|
| Nhóm của sản phẩm | `Products.CategoryId → Categories.GroupId → ProductGroups` (NULL = `laptop`) | — |
| Giá bán sản phẩm **không** có biến thể | `Products.Price` (niêm yết) và `Products.Discount` (%); giá cuối = `Math.Round(Price × (1 − Discount/100), 0, AwayFromZero)` | — |
| Giá bán sản phẩm **có** biến thể | `ProductVariants.Price` = giá bán cuối, `CompareAtPrice` = giá niêm yết. **Không** áp thêm `Products.Discount`. | `Products.Price`/`Discount` của sản phẩm có biến thể = giá niêm yết/phần trăm của biến thể mặc định (chỉ để màn cũ hiển thị) |
| Tồn kho | `Inventories.CurrentStock` theo **đơn vị bán**: một dòng `VariantId IS NULL` cho sản phẩm không biến thể, một dòng cho mỗi biến thể | `Products.InStock` = tổng các dòng **biến thể** nếu sản phẩm có dòng biến thể (dòng `VariantId IS NULL` cũ, nếu còn, không được cộng), ngược lại = dòng cấp sản phẩm; `ProductVariants.StockQuantity` = dòng của biến thể |
| Lịch sử kho | `InventoryHistories`: nhập (+), xuất (−); bán hàng `TransactionType='Sale'`, `ReferenceType='Order'`, `ReferenceId=OrderId`, số **âm**; hoàn kho của đơn: số dương, cùng `ReferenceType='Order'` | — |
| Thông số mô tả | Laptop cũ: `ProductSpecifications` (CPU, RAM, Storage, GPU, Screen, OS, Ports, Weight, Battery). Mọi nhóm: `ProductSpecValues`. API đọc ghép: ưu tiên `ProductSpecValues`, thiếu thì lấy cột cũ theo bảng ánh xạ mục 3.3 | — |
| Thuộc tính tạo biến thể | `ProductVariantValueMap` (VariantId, AttributeValueId) — đã có | — |

**Đơn vị bán (sellable unit)** = (ProductId, VariantId?). Quy tắc chọn khi client không gửi `variantId`:
1. Sản phẩm không có biến thể đang bán → đơn vị cấp sản phẩm.
2. Có đúng một biến thể đang bán, hoặc có biến thể `IsDefault` đang bán → biến thể đó (giỏ cũ chỉ có `productId` vẫn mua được).
3. Còn lại → lỗi 422 "Vui lòng chọn phiên bản".

`variantId` gửi lên phải thuộc đúng `productId` và đang bán, nếu không → 422. Sản phẩm/biến thể ẩn, danh mục hoặc nhóm ẩn → không bán được.

## 2. Schema (cộng thêm)

Bảng mới: `ProductGroups`, `CategoryAttributes`, `ProductSpecValues`. Cột mới:

| Bảng | Cột |
|---|---|
| Categories | `GroupId int NULL` FK → ProductGroups (NO ACTION), `IX_Categories_GroupId` |
| Products | `IsFeatured bit NOT NULL DEFAULT 0` |
| ProductAttributes | `DataType varchar(20) NOT NULL DEFAULT 'Option'` (CHECK Text/Number/Boolean/Option/MultiOption), `Unit nvarchar(20)`, `Description nvarchar(300)`, `MinValue/MaxValue decimal(18,4)` |
| ProductAttributeValues | `Slug varchar(120) NULL`, `UX_PAV_Attribute_Slug (AttributeId, Slug) WHERE Slug IS NOT NULL` |
| ProductVariants | `Name nvarchar(200)`, `ImageId int` FK → ProductImages (NO ACTION), `IsDefault bit DEFAULT 0`, `DisplayOrder int DEFAULT 0`, `UpdatedAt datetime2`; CHECK `Price >= 0`, `CompareAtPrice IS NULL OR CompareAtPrice >= Price`; `UX_ProductVariants_Barcode WHERE Barcode IS NOT NULL`; `UX_ProductVariants_Product_Default (ProductId) WHERE IsDefault = 1` |
| Inventories | `VariantId int NULL` FK → ProductVariants (NO ACTION); `UX_Inventories_Product_NoVariant (ProductId) WHERE VariantId IS NULL`; `UX_Inventories_Variant (VariantId) WHERE VariantId IS NOT NULL`; CHECK `CurrentStock >= 0` |
| ShoppingCartItems | `VariantId int NULL` FK (NO ACTION); `UX_ShoppingCartItems_Cart_Product_NoVariant (ShoppingCartId, ProductId) WHERE VariantId IS NULL`; `UX_ShoppingCartItems_Cart_Variant (ShoppingCartId, VariantId) WHERE VariantId IS NOT NULL` |
| OrderItems | `VariantId int NULL` FK (NO ACTION), snapshot `ProductName nvarchar(200)`, `VariantName nvarchar(200)`, `ListPrice decimal(18,2)` (UnitPrice = giá bán cuối, SKU đã có) |
| Orders | `IdempotencyKey varchar(64) NULL`, `UX_Orders_User_IdempotencyKey (UserId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL` |

DDL chuẩn: `Database/00_schema_full.sql` (sinh từ model EF). Nâng cấp DB cũ: `Database/21_catalog_multigroup.sql`.

## 3. Dữ liệu cấu hình (do script 21 tạo, không phải dữ liệu demo)

### 3.1 Nhóm (Id cố định)

| Id | Code | Name | Icon | DisplayOrder |
|---|---|---|---|---|
| 1 | laptop | Laptop | laptop | 1 |
| 2 | pc | PC Gaming | pc-case | 2 |
| 3 | ghe-gaming | Ghế gaming | armchair | 3 |
| 4 | chuot | Chuột máy tính | mouse | 4 |
| 5 | ban-phim | Bàn phím | keyboard | 5 |

Danh mục hiện có (laptop: Ultrabook, Notebook, Netbook, Gaming, 2 in 1, Workstation…) giữ nguyên Id/slug/ParentId, gán `GroupId = 1`.
Danh mục gốc cho nhóm mới (khóa tự nhiên = slug; slug đã tồn tại ở danh mục khác nhóm → báo xung đột, không ghi đè):

| Nhóm | Name | Slug | DisplayOrder |
|---|---|---|---|
| pc | PC Gaming | pc-gaming | 20 |
| ghe-gaming | Ghế gaming | ghe-gaming | 30 |
| chuot | Chuột máy tính | chuot-may-tinh | 40 |
| ban-phim | Bàn phím | ban-phim | 50 |

### 3.2 Thuộc tính (khóa tự nhiên = `ProductAttributes.Slug`)

Đã có (giữ Id, đặt `DataType='Option'`): `cpu` CPU, `gpu` GPU, `ram` RAM, `ssd` SSD, `color` Màu sắc.

Mới:

| Slug | Name | DataType | Unit | Min–Max | Giá trị hợp lệ (Option/MultiOption, theo DisplayOrder; slug trong ngoặc) |
|---|---|---|---|---|---|
| man-hinh | Màn hình | Text | | | |
| pin | Pin | Text | | | |
| khoi-luong | Khối lượng | Text | | | |
| he-dieu-hanh | Hệ điều hành | Text | | | |
| cong-ket-noi | Cổng kết nối | Text | | | |
| mainboard | Mainboard | Text | | | |
| psu | Nguồn (PSU) | Text | | | |
| vo-case | Vỏ case | Text | | | |
| chat-lieu | Chất liệu | Option | | | Da PU (da-pu), Lưới (luoi), Vải (vai) |
| tai-trong | Tải trọng | Number | kg | 0–300 | |
| goc-nga | Góc ngả | Number | ° | 90–180 | |
| tay-vin | Tay vịn | Option | | | Cố định (co-dinh), 2D (2d), 3D (3d), 4D (4d) |
| goi-tua-co | Gối tựa cổ | Boolean | | | |
| dpi | DPI tối đa | Number | DPI | 100–50000 | |
| ket-noi | Kết nối | MultiOption | | | USB (usb), USB-C (usb-c), Không dây 2.4GHz (khong-day-2-4ghz), Bluetooth (bluetooth) |
| khoi-luong-g | Khối lượng | Number | g | 1–2000 | |
| so-nut | Số nút | Number | nút | 1–30 | |
| layout | Layout | Option | | | Full size (full-size), TKL (tkl), 75% (75), 68 phím (68-phim) |
| switch | Switch | Option | | | Red (red), Brown (brown), Blue (blue), Yellow (yellow), Linear (linear) |
| hot-swap | Hot swap | Boolean | | | |
| led | Đèn LED | Option | | | RGB (rgb), Đơn sắc (don-sac), Không LED (khong-led) |
| tinh-nang | Tính năng | MultiOption | | | Cuộn ngang (cuon-ngang), Silent click (silent-click), Núm xoay (num-xoay) |

Giá trị mới cho thuộc tính cũ cũng có slug. Giá trị cũ (không có slug) giữ nguyên; API dùng `slug ?? id` làm khóa lọc.

### 3.3 Bộ thuộc tính theo nhóm (`CategoryAttributes`, CategoryId = NULL)

Cột: Ord = DisplayOrder, Req = IsRequired, Flt = IsFilterable, Cmp = IsComparable, Card = ShowOnCard, Var = IsVariantOption, Template = DisplayTemplate, Section.

**laptop** (thông số đọc từ `ProductSpecifications` nếu chưa có `ProductSpecValues`; ánh xạ cột cũ: cpu→CPU, gpu→GPU, ram→RAM, ssd→Storage, man-hinh→Screen, pin→Battery, khoi-luong→Weight, he-dieu-hanh→OS, cong-ket-noi→Ports)

| Ord | Attr | Req | Flt | Cmp | Card | Var | Template | Section |
|---|---|---|---|---|---|---|---|---|
| 1 | cpu | 0 | 0 | 1 | 1 | 1 | | Hiệu năng |
| 2 | gpu | 0 | 0 | 1 | 1 | 1 | | Hiệu năng |
| 3 | ram | 0 | 0 | 1 | 1 | 1 | | Hiệu năng |
| 4 | ssd | 0 | 0 | 1 | 1 | 1 | | Lưu trữ |
| 5 | man-hinh | 0 | 0 | 1 | 0 | 0 | | Màn hình |
| 6 | pin | 0 | 0 | 1 | 0 | 0 | | Pin & khối lượng |
| 7 | khoi-luong | 0 | 0 | 1 | 0 | 0 | | Pin & khối lượng |
| 8 | he-dieu-hanh | 0 | 0 | 1 | 0 | 0 | | Phần mềm |
| 9 | cong-ket-noi | 0 | 0 | 1 | 0 | 0 | | Kết nối |
| 10 | color | 0 | 0 | 0 | 0 | 1 | | Thiết kế |

(Laptop không bật lọc thuộc tính vì dữ liệu cũ là văn bản tự do; giữ nguyên bộ lọc giá/hãng/danh mục.)

**pc**

| Ord | Attr | Req | Flt | Cmp | Card | Var | Template | Section |
|---|---|---|---|---|---|---|---|---|
| 1 | cpu | 1 | 1 | 1 | 1 | 0 | | Hiệu năng |
| 2 | gpu | 1 | 1 | 1 | 1 | 0 | | Hiệu năng |
| 3 | ram | 1 | 1 | 1 | 1 | 0 | RAM {value} | Hiệu năng |
| 4 | ssd | 1 | 1 | 1 | 1 | 0 | SSD {value} | Lưu trữ |
| 5 | mainboard | 0 | 0 | 1 | 0 | 0 | | Linh kiện |
| 6 | psu | 0 | 0 | 1 | 0 | 0 | | Linh kiện |
| 7 | vo-case | 0 | 0 | 1 | 0 | 0 | | Linh kiện |
| 8 | color | 0 | 0 | 0 | 0 | 1 | | Thiết kế |

**ghe-gaming**

| Ord | Attr | Req | Flt | Cmp | Card | Var | Template | Section |
|---|---|---|---|---|---|---|---|---|
| 1 | chat-lieu | 1 | 1 | 1 | 1 | 0 | | Chất liệu |
| 2 | color | 0 | 1 | 1 | 1 | 1 | | Chất liệu |
| 3 | goi-tua-co | 0 | 1 | 1 | 1 | 0 | Gối tựa cổ | Tiện nghi |
| 4 | tay-vin | 0 | 1 | 1 | 1 | 0 | Tay vịn {value} | Tiện nghi |
| 5 | goc-nga | 0 | 1 | 1 | 1 | 0 | Ngả {value}° | Tiện nghi |
| 6 | tai-trong | 1 | 1 | 1 | 1 | 0 | Tải trọng {value}kg | Kích thước & tải trọng |

**chuot**

| Ord | Attr | Req | Flt | Cmp | Card | Var | Template | Section |
|---|---|---|---|---|---|---|---|---|
| 1 | so-nut | 0 | 1 | 1 | 1 | 0 | {value} nút | Thiết kế |
| 2 | khoi-luong-g | 0 | 1 | 1 | 1 | 0 | {value}g | Thiết kế |
| 3 | tinh-nang | 0 | 1 | 1 | 1 | 0 | | Thiết kế |
| 4 | dpi | 1 | 1 | 1 | 1 | 0 | {value} DPI | Cảm biến |
| 5 | ket-noi | 1 | 1 | 1 | 1 | 0 | | Kết nối |
| 6 | color | 0 | 0 | 0 | 0 | 1 | | Thiết kế |

**ban-phim**

| Ord | Attr | Req | Flt | Cmp | Card | Var | Template | Section |
|---|---|---|---|---|---|---|---|---|
| 1 | layout | 0 | 1 | 1 | 1 | 0 | | Thiết kế |
| 2 | tinh-nang | 0 | 1 | 1 | 1 | 0 | | Thiết kế |
| 3 | switch | 0 | 1 | 1 | 1 | 1 | {value} switch | Switch |
| 4 | hot-swap | 0 | 1 | 1 | 1 | 0 | Hot swap | Switch |
| 5 | led | 0 | 1 | 1 | 1 | 0 | LED {value} | Thiết kế |
| 6 | ket-noi | 1 | 1 | 1 | 1 | 0 | | Kết nối |
| 7 | color | 0 | 0 | 0 | 0 | 1 | | Thiết kế |

Hiển thị tóm tắt (`specSummary`): theo Ord, chỉ thuộc tính Card có giá trị. Template null → `"{value}"` (+ `" {unit}"` với Number có đơn vị khác `°/g/kg`... nếu không có template). Number định dạng vi-VN (`12.000`). Boolean: hiện Template (hoặc Name) khi `true`, bỏ qua khi `false`/thiếu. MultiOption: mỗi giá trị một mục.

## 4. Dữ liệu demo (script 22, chỉ cho Development/test)

Nguồn: `fe-LaptopShop/app/docs/claude/gear-demo.json` và 16 ảnh `fe-LaptopShop/app/public/images/market/*.webp` (sao chép vào `E-LaptopShop/wwwroot/images/market/`, URL `/images/market/{slug}.webp`, FE tự ghép `VITE_API_BASE_URL`).

- Thương hiệu demo: `E-LaptopShop Gear` (slug `elaptopshop-gear`).
- Mỗi dòng → 1 sản phẩm (slug sinh từ tên, ví dụ `pc-gaming-nova-g5-rgb`) + 1 biến thể mặc định, SKU = `DEMO-` + upper(slug demo) (`DEMO-PC-1`, `DEMO-GHE-GAMING-3`…). SKU là khóa tự nhiên của seed.
- Biến thể: `Price = price`, `CompareAtPrice = original` (đúng số trong JSON); sản phẩm: `Price = original`, `Discount` = phần trăm làm tròn 2 chữ số (chỉ hiển thị cũ).
- Ảnh chính: ProductImages `IsMain = 1`, biến thể `ImageId` trỏ ảnh đó.
- Tồn thử nghiệm: PC 8, ghế 12, chuột 40, bàn phím 25 (dòng Inventories theo biến thể).
- Thông số (không bịa — thiếu thì bỏ trống):

| Demo slug | Thông số |
|---|---|
| pc-1 | cpu Core i5-12400F, gpu RTX 4060, ram 16GB, ssd 512GB |
| pc-2 | cpu Ryzen 5 7500F, gpu RTX 4060 Ti, ram 32GB, ssd 1TB |
| pc-3 | cpu Ryzen 5 5600, gpu RX 6600, ram 16GB, ssd 512GB |
| pc-4 | cpu Core i7-14700F, gpu RTX 4070, ram 32GB, ssd 1TB |
| ghe-gaming-1 | chat-lieu Da PU, color Đen đỏ, goc-nga 150, tai-trong 120 |
| ghe-gaming-2 | chat-lieu Da PU, color Kem, goi-tua-co true, tai-trong 130 |
| ghe-gaming-3 | chat-lieu Lưới, tay-vin 3D, tai-trong 120 |
| ghe-gaming-4 | chat-lieu Da PU, color Hồng trắng, goc-nga 155, tai-trong 110 |
| chuot-1 | so-nut 6, dpi 12000, ket-noi Không dây 2.4GHz |
| chuot-2 | khoi-luong-g 58, dpi 16000, ket-noi Không dây 2.4GHz |
| chuot-3 | tinh-nang Cuộn ngang, dpi 8000, ket-noi Bluetooth |
| chuot-4 | tinh-nang Silent click, dpi 1600, ket-noi Bluetooth |
| ban-phim-1 | layout Full size, switch Red, led RGB, ket-noi USB |
| ban-phim-2 | layout 75%, hot-swap true, ket-noi Bluetooth + USB-C |
| ban-phim-3 | layout 68 phím, switch Yellow, ket-noi USB-C |
| ban-phim-4 | tinh-nang Núm xoay, switch Linear, ket-noi Không dây 2.4GHz |

Giá trị Option chưa có (CPU/GPU mẫu, màu ghế) được seed thêm vào danh sách giá trị của thuộc tính với slug.

## 5. API (tóm tắt — chi tiết ở `10_MULTI_GROUP_HANDOFF.md`)

- `GET /api/v1/Products/GetAllProducts`: thêm `group` (mã nhóm hoặc `all`), `includeSubcategories`, `onSale`, `finalPriceMin`/`finalPriceMax` (giá bán cuối), `attr` lặp lại dạng `ma-thuoc-tinh:khoa1,khoa2` hoặc `ma-so:min-max`. `search` không phân biệt dấu (kể cả đ/d). Thứ tự luôn có tie-break theo Id. `minPrice`/`maxPrice` giữ nghĩa cũ (giá niêm yết `Products.Price`).
  - Không truyền `group` và `categoryId`: lời gọi kiểu cửa hàng (`isActive=true` hoặc người gọi không có quyền `products.view`) → mặc định `laptop`; màn quản trị (có quyền, không truyền `isActive`) → mọi nhóm.
  - Người không có `products.view` luôn bị ép `isActive=true` (không lộ sản phẩm ẩn).
- `GET /api/v1/catalog/groups`, `/catalog/categories/tree`, `/catalog/filters`, `/catalog/search/quick`, `/catalog/products/{id}/related`, `/catalog/compare?ids=`, `/catalog/home`.
- `POST /api/v1/ShoppingCart/items` nhận thêm `variantId`; `POST /api/v1/ShoppingCart/merge` gộp giỏ khách.
- Đặt hàng (`POST /api/v1/orders`, `POST /api/v1/orders/guest`): giá và tồn tính ở server, trừ kho nguyên tử trong một transaction, header `Idempotency-Key` chống tạo trùng. `CustomPrice` bị bỏ qua.
- Hủy/hoàn: hoàn kho theo sổ kho của đơn (chỉ hoàn phần đã trừ còn lại) dưới khóa hàng đơn → không bao giờ hoàn hai lần.
