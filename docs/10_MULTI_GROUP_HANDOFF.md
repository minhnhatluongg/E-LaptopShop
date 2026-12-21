# 10 · Bàn giao: cửa hàng đa ngành hàng (laptop, PC, ghế, chuột, bàn phím)

**Viết cho:** người vận hành và phát triển backend E-LaptopShop (nhánh `features/banners_config`, ngày 2026-12-18).
**Yêu cầu gốc:** `fe-LaptopShop/app/docs/claude/PROMPT-BACKEND.md`.

**Tài liệu kèm theo:**
- Hợp đồng dữ liệu: [09_MULTI_GROUP_CATALOG_DESIGN.md](09_MULTI_GROUP_CATALOG_DESIGN.md)
- Hướng dẫn chuyển FE: [11_FE_MIGRATION_GEAR_TO_API.md](11_FE_MIGRATION_GEAR_TO_API.md)
- Request mẫu: [http/catalog-multigroup.http](http/catalog-multigroup.http)

Chưa commit. Chưa chạy gì trên Azure hay DB dùng chung. Mọi kiểm thử chạy trên LocalDB, DB tên `ELS_Test_*`.

---

## 1. Việc cần làm trên Azure (người vận hành tự chạy)

> **Thứ tự bắt buộc:** chạy xong 21 (apply) **trước** khi chạy bản API mới trỏ vào Azure. API mới đọc các cột/bảng mới, nên DB chưa nâng cấp sẽ lỗi `Invalid column name`. API cũ vẫn chạy được trên DB đã nâng cấp vì schema chỉ được cộng thêm.

1. **Backup:** dùng point-in-time restore của Azure SQL, hoặc xuất `.bacpac`.
2. Nếu chưa chạy lại 18 → 19 → 20 sau lần sửa trước, chạy theo đầu file `run-all.ps1`. **Không chạy lại `run-all.ps1`** trên DB đang có dữ liệu.
3. Xem trước (chạy trong transaction rồi ROLLBACK):
   ```powershell
   sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=dryrun -i .\Database\21_catalog_multigroup.sql
   ```
   Đọc báo cáo: không có mục chặn, và số sản phẩm, số laptop, fingerprint TRƯỚC = SAU.
4. Áp dụng:
   ```powershell
   sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=apply -i .\Database\21_catalog_multigroup.sql
   ```
5. Triển khai bản API mới.
6. Seed demo (`22_seed_gear_demo.sql`) **chỉ dành cho DB Development**. Script tự từ chối nếu thiếu `-v Env=Development`. Không chạy trên Azure production.

Lưu ý khi chạy:
- Mật khẩu: để sqlcmd hỏi, hoặc đặt `SQLCMDPASSWORD`. Không ghi `-P` trên dòng lệnh.
- **Không đặt biến môi trường tên `Mode`, `Force`, `Env`**, vì sqlcmd sẽ đọc nhầm làm biến script.
- Exit code 1 nghĩa là bị chặn hoặc lỗi, và DB không đổi.

## 2. Thứ tự script

| Trường hợp | Lệnh |
|---|---|
| DB mới, rỗng (LocalDB/dev) | `.\Database\run-all.ps1 -Server "(localdb)\MSSQLLocalDB" -Database <db> -Trusted -Apply -SeedDemo -Env Development -ConfirmTarget <db>`. Chạy 00..20 → 21 dry-run → 21 apply → 22. Bỏ `-Apply` thì 21 chỉ dry-run |
| DB đang chạy (Azure) | Mục 1: chỉ 21 (dryrun rồi apply) |
| Gỡ 21 | Mục 3 |

`run-all.ps1` bắt gõ lại tên DB trước khi kết nối, trừ khi truyền `-ConfirmTarget`. Sai tên thì dừng.

**Không dùng EF migration để tạo DB mới.** `E-LaptopShop.Infra/Migrations` chỉ có `InitialCreate` cũ. Khi API khởi động, `DbInitializer` gọi `MigrateAsync()`:
- Trên DB đã có bảng: không làm gì với schema. Không có migration mới nào được thêm.
- Trên DB rỗng: sẽ tạo schema cũ, thiếu bảng.

Vì vậy DB mới phải tạo bằng `Database/00_schema_full.sql` (đã sinh lại theo model hiện tại, 56 bảng).

## 3. Rollback 21

```powershell
sqlcmd ... -v Mode=dryrun Force=0 -i .\Database\21_catalog_multigroup_rollback.sql   # xem trước
sqlcmd ... -v Mode=apply  Force=0 -i .\Database\21_catalog_multigroup_rollback.sql   # gỡ
```

- **Chỉ gỡ được DB đã chạy 21 bằng script này.** 21 ghi các marker `ELS21_*` (extended property trên `dbo.ProductGroups`). DB tạo mới từ `00_schema_full.sql` không có marker, nên rollback từ chối với mã 52205. Đó là thiết kế, vì schema của DB này vốn đã mới.
- **Từ chối khi đã có dữ liệu mới** (mã 52211), ví dụ:
  - giá trị thông số, biến thể mới hoặc đã sửa, tồn kho biến thể lệch
  - giỏ hoặc đơn có biến thể, sản phẩm nổi bật, danh mục đổi nhóm
  - Danh sách đầy đủ được in ra.
- `Force=1` vẫn gỡ, và **xóa dữ liệu trong các bảng/cột mới**: thông số, dòng tồn theo biến thể và lịch sử của chúng (tồn được chép ngược vào `ProductVariants.StockQuantity` trước).
- **Không bao giờ gỡ được** (mã 52210) khi có phiếu kiểm kho tham chiếu dòng tồn biến thể.
- Trình tự gỡ:
  1. Đảo lại đúng các dòng lịch sử `Sale` mà 21 đã đổi dấu (theo Id đã ghi).
  2. Xóa dữ liệu cấu hình 21 đã thêm.
  3. Drop index, FK, CHECK, 3 bảng và 20 cột.
  4. Kiểm tra fingerprint Products/Variants/OrderItems không đổi.
- Trước khi gỡ trên Azure, **cách an toàn hơn là restore bản backup** ở mục 1.
- Sau khi gỡ DB, phải quay lại bản API cũ.

## 4. Thay đổi chính

### 4.1 Database
| File | Nội dung |
|---|---|
| `Database/21_catalog_multigroup.sql` (mới) | Nâng cấp cộng thêm: một transaction, dry-run/apply, kiểm tra đích + kiểm tra trước (INV_DUP, INV_NEG, CART_DUP, BARCODE_DUP, VARIANT_PRICE, PAV_SLUG, COL_TYPE), báo cáo trước/sau + fingerprint, marker cho rollback |
| `Database/21_catalog_multigroup_rollback.sql` (mới) | Mục 3 |
| `Database/22_seed_gear_demo.sql` (mới) | 16 sản phẩm demo từ `gear-demo.json`. Chỉ chạy với `Env=Development`. Idempotent theo slug/SKU `DEMO-*`; xung đột slug thì báo và bỏ qua, không ghi đè |
| `Database/00_schema_full.sql` | Sinh lại từ EF model (56 bảng) |
| `Database/run-all.ps1` | `-Apply`, `-SeedDemo`, `-Env`, `-ConfirmTarget` |
| `E-LaptopShop/wwwroot/images/market/*.webp` | 16 ảnh demo, API phục vụ ở `/images/market/...` |

**Dữ liệu demo** (giá bán = `price`, giá niêm yết = `original` trong JSON, khớp từng đồng):
- 16 sản phẩm, mỗi sản phẩm một biến thể mặc định `DEMO-<SLUG>`, kèm ảnh chính, dòng tồn biến thể, dòng lịch sử mở kho và 57 giá trị thông số.
- `Products.Price` = giá niêm yết. `Products.Discount` = % làm tròn 2 chữ số, **chỉ là bản phản chiếu**, không dùng để tính tiền.

### 4.2 Domain / EF
- Bảng mới: `ProductGroups` (Id 1–5: laptop, pc, ghe-gaming, chuot, ban-phim), `CategoryAttributes`, `ProductSpecValues`.
- Cột mới:
  - `Categories.GroupId`
  - `Products.IsFeatured`
  - `ProductAttributes`: `DataType`, `Unit`, `Description`, `MinValue`, `MaxValue`
  - `ProductAttributeValues.Slug`
  - `ProductVariants`: `Name`, `ImageId`, `IsDefault`, `DisplayOrder`, `UpdatedAt`
  - `Inventories.VariantId`
  - `ShoppingCartItems.VariantId`
  - `OrderItems`: `VariantId`, `ProductName`, `VariantName`, `ListPrice`
  - `Orders.IdempotencyKey`
- Kèm index (gồm index lọc), CHECK và FK. Chi tiết ở tài liệu 09 §2.

### 4.3 Application / Infra / API
- **Giá:** `Common/Catalog/CatalogPricing.cs`, một quy tắc giá duy nhất:
  - Sản phẩm thường: giá cuối = `Price × (1 − Discount/100)`, làm tròn đồng.
  - Có biến thể: giá cuối = `ProductVariants.Price`.
- **Catalog:** `Infra/Services/Commerce/CatalogService*.cs`. Tìm kiếm, lọc, hiển thị/ẩn, giá, thông số, nhóm, cây danh mục, bộ lọc, tìm nhanh, liên quan, so sánh, trang chủ. Không N+1 (projection + split query), có `CancellationToken`.
- **Đơn vị bán:** `SellableUnitResolver`.
- **Giỏ:** `CartService`: biến thể, gộp giỏ, làm mới giá.
- **Đặt hàng:** `OrderPlacementService`:
  - Giá và tồn do server tính.
  - Trừ kho nguyên tử có điều kiện.
  - Snapshot tên, SKU, biến thể, giá.
  - Chống trùng bằng `Idempotency-Key`.
  - Hủy kèm hoàn kho đúng một lần.
- **Handler đã chuyển sang các service trên:**
  - Đơn hàng: `CreateOrder`, `CreateGuestOrder`, `CancelOrder`, `UpdateOrderStatus` (hoàn kho chỉ khi chính lời gọi này chuyển được trạng thái).
  - Giỏ: `AddToCart`, `UpdateCartItem`, `GetCart`.
  - Sản phẩm: `GetAllProducts`.
  - `WarrantyService` dùng tên snapshot.
- **Controller:**
  - `CatalogController` (mới).
  - `ProductsController`: `GetById` ẩn với khách, `batch` một truy vấn.
  - `ProductDetailController`: kiểm tra hiển thị + bổ sung biến thể/thông số.
  - `ShoppingCartController`: thêm `POST merge`.
  - `OrdersController`: header `Idempotency-Key`; lỗi 409/422 trả đúng `errorCode`; 403 trả envelope.
- `StockLedger.GetOrCreateAsync`: thêm tham số tùy chọn `variantId`, giữ nguyên chữ ký cũ.
- `Program.cs`: thêm `public partial class Program { }` để test dựng API trong tiến trình.

**Endpoint mới / mở rộng** (tất cả giữ envelope `ApiResponse`, mã lỗi và quyền cũ):

| Method | Route | Quyền |
|---|---|---|
| GET | `/api/v1/Products/GetAllProducts`. Thêm: `group`, `includeSubcategories`, `onSale`, `finalPriceMin/Max`, `attr`; tìm không dấu; sort ổn định. Vẫn có `totalCount` | công khai |
| GET | `/api/v1/Products/GetProductById/{id}`, `/api/v1/ProductDetail/{id}`, `/by-slug/{slug}`. Sản phẩm ẩn trả 404 với khách | công khai |
| POST | `/api/v1/Products/batch` (tối đa 100, giữ thứ tự, bỏ sản phẩm ẩn) | công khai |
| GET | `/api/v1/Catalog/groups`, `categories/tree`, `filters`, `search/quick`, `products/{id}/related`, `compare`, `home` | công khai |
| POST | `/api/v1/ShoppingCart/merge` | đăng nhập |
| POST | `/api/v1/Orders`, `/api/v1/Orders/guest` + header `Idempotency-Key` | như cũ |

*(Endpoint quản trị: mục 4.4.)*

### 4.4 Quản trị (CRUD)

Mọi endpoint quản trị:
- yêu cầu đăng nhập và quyền: ẩn danh 401, thiếu quyền 403
- validate và trả lỗi bằng envelope chung có `errorCode`
- ghi audit (`AuditLogs`)
- nhận `CancellationToken`

Logic nằm ở `Infra/Services/Commerce/AdminCatalogService.cs`.

**Nhóm sản phẩm:** `/api/v1/admin/catalog`
| Method | Route | Quyền | Ghi chú |
|---|---|---|---|
| GET | `groups`, `groups/{id}` | `categories.manage` hoặc `products.view` | Gồm cả nhóm đang tắt, kèm số danh mục và số thuộc tính |
| POST | `groups` | `categories.manage` | `code` dạng `a-z0-9-`, tối đa 50 ký tự, không nhận `all`, không đổi được sau khi tạo. Trả 201. Lỗi: 400 `INVALID_GROUP_CODE`; 409 `GROUP_CODE_EXISTS` |
| PUT / PATCH | `groups/{id}`, `groups/{id}/status`, `/activate`, `/deactivate` | `categories.manage` | Tắt nhóm thì **toàn bộ sản phẩm của nhóm bị ẩn** khỏi phía công khai. Không tắt hoặc xóa được `laptop` (422 `SYSTEM_GROUP`) |
| DELETE | `groups/{id}` | `categories.manage` | 409 `GROUP_IN_USE` nếu còn danh mục |

**Bộ thuộc tính:**
| Method | Route | Quyền | Ghi chú |
|---|---|---|---|
| GET | `groups/{groupId}/attributes?categoryId=` | `products.view` hoặc `products.manage` | `items` (đúng phạm vi) và `effective` (đã gộp: danh mục ghi đè nhóm) |
| PUT | `groups/{groupId}/attributes?categoryId=` | `products.manage` | Thay cả bộ trong 1 transaction. Template chỉ nhận `{value}`. Thuộc tính làm trục biến thể phải là Option/MultiOption |

**Thông số sản phẩm:**
| Method | Route | Quyền | Ghi chú |
|---|---|---|---|
| GET | `products/{id}/specs` | `products.view` hoặc `products.manage` | Giá trị hiện có, lựa chọn, thông số bắt buộc còn thiếu, giá trị laptop cũ |
| PUT | `products/{id}/specs?draft=false` | `products.manage` | Validate theo bộ thuộc tính của nhóm. Lỗi: 422 `ATTRIBUTE_NOT_IN_GROUP`; 400 `INVALID_SPECS` (sai kiểu, giá trị không thuộc thuộc tính, Option phải đúng 1 giá trị, số ngoài Min/Max); 422 `REQUIRED_SPECS_MISSING` (bỏ qua khi `draft=true`) |

**Giá, khuyến mãi, nổi bật:**
| Method | Route | Quyền | Ghi chú |
|---|---|---|---|
| GET / PUT | `products/{id}/pricing` | xem: `products.view`/`products.manage`; sửa: `products.manage` | Không biến thể: `{listPrice, discountPercent}` (0–100, tối đa 2 chữ số thập phân). Có biến thể: `{variants:[{id, price, compareAtPrice}]}`; gửi giá cấp sản phẩm thì 400 `PRODUCT_HAS_VARIANTS`. Ghi `PRICE_CHANGED`, hiện ở `GET Products/GetPriceHistory/{id}` |
| PATCH | `products/{id}/featured` | `products.manage` | Dùng cho mục "nổi bật" ở trang chủ |

**Thuộc tính và biến thể:** `/api/v1`, route cũ giữ nguyên.
| Method | Route | Quyền | Ghi chú |
|---|---|---|---|
| GET | `product-attributes` | công khai | Thêm `dataType`, `unit`, `min/max`, slug giá trị |
| POST / PUT / DELETE | `product-attributes[/{id}]`, `.../values`, `product-attributes/values/{valueId}` | `products.manage` | Slug giá trị tự sinh ASCII. Lỗi 409: `ATTRIBUTE_HAS_SPEC_VALUES` (đổi DataType khi đã có dữ liệu), `*_IN_USE`, `*_SLUG_EXISTS` |
| GET | `products/{id}/variants` | công khai | Sản phẩm ẩn trả 404 với khách; khách chỉ thấy biến thể đang bán và không thấy giá vốn |
| POST | `products/{id}/variants` (mới), `.../bulk` (nay nguyên tử), `.../preview` | `products.manage` | `name`, `imageId` (phải là ảnh của chính sản phẩm), `isDefault`, `displayOrder`. `compareAtPrice ≥ price`. SKU/Barcode trùng: 409. `stockQuantity` = tồn đầu kỳ, tạo dòng tồn biến thể + lịch sử mở kho |
| PUT | `variants/{id}` | `products.manage` | Đổi `stockQuantity` cần thêm quyền `inventory.adjust` (403 `INVENTORY_ADJUST_REQUIRED`) và được ghi như một lần điều chỉnh kho. Nên dùng màn kho |
| DELETE | `variants/{id}` | `products.manage` | Biến thể đã có đơn, giỏ, phiếu kiểm kho, tồn ≠ 0 hoặc lịch sử kho: **chỉ ngừng bán** (message nói rõ). Còn lại: xóa hẳn |

Sau mọi thay đổi biến thể, hệ thống tự đảm bảo:
- Sản phẩm luôn có đúng một biến thể mặc định đang bán.
- `Products.Price/Discount` và `Products.InStock` được đồng bộ theo quy tắc ở tài liệu 09 §1.

**Danh mục:** `/api/v1/Categories`, route cũ.
- Tạo và sửa nhận thêm `groupId`, `parentId`, `displayOrder`; sửa nhận thêm `isActive`.
- Nhóm được xác định theo thứ tự: nhóm được chọn, nếu không thì nhóm của cha, nếu là gốc thì `laptop`.
- Lỗi: con khác nhóm cha → 422 `CATEGORY_GROUP_MISMATCH`; vòng cha-con → 422 `CATEGORY_CYCLE`; trùng tên cùng cấp → 409.
- Đổi nhóm của danh mục thì các danh mục con đi theo.

**Kho:** `/api/v1/inventory`, route và quyền cũ.
- `adjust` và `settings` nhận thêm `variantId`.
  - Biến thể không thuộc sản phẩm: 400 `VARIANT_NOT_IN_PRODUCT`.
  - Sản phẩm nhiều biến thể, không có mặc định, mà không gửi `variantId`: 422 `VARIANT_REQUIRED`.
- Danh sách và lịch sử có thêm `variantId`, `sku`, `variantName`, `isSellableUnit`, cùng lọc/tìm theo SKU.
- Tổng hợp không cộng trùng dòng tồn cấp sản phẩm cũ của sản phẩm đã có biến thể.

**Giới hạn đã biết:**
- **Thêm biến thể đầu tiên cho sản phẩm còn tồn cấp sản phẩm:** tồn cũ vẫn nằm ở dòng cấp sản phẩm, được đánh dấu `isSellableUnit = false`, và **không còn bán được**. Khi đó đơn vị bán là biến thể, với tồn đầu kỳ nhập lúc tạo.
  - Nên điều chỉnh tồn cấp sản phẩm về 0 **trước** khi tạo biến thể, rồi nhập tồn đầu kỳ cho từng biến thể.
  - Sau khi đã có biến thể, màn kho không còn trỏ tới dòng cũ được.
- Phiếu nhập và kiểm kho vẫn theo sản phẩm. Phiếu nhập rơi vào biến thể duy nhất hoặc biến thể mặc định; sản phẩm nhiều biến thể không có mặc định sẽ bị từ chối.
- Xóa danh mục giữ hành vi cũ.

## 5. Hành vi cần biết

1. **Nhóm mặc định.** `GetAllProducts` không có `group`/`categoryId`:
   - Có `isActive=true`, hoặc người gọi không có quyền `products.view`: chỉ trả **laptop**, để màn laptop cũ không đổi.
   - Admin không truyền `isActive`: trả mọi nhóm.
   - Muốn tất cả nhóm thì truyền `group=all`.
2. **Ẩn sản phẩm.** Sản phẩm bị ẩn khi `IsActive=0`, **hoặc** danh mục (kể cả danh mục cha) bị ẩn/xóa, **hoặc** nhóm bị tắt. Sản phẩm ẩn không xuất hiện ở tìm kiếm, chi tiết, batch, liên quan, so sánh, trang chủ, và không mua được. Người có `products.view` vẫn xem được (màn quản trị).
3. **Tồn kho.** `Inventories` là nguồn sự thật, mỗi đơn vị bán một dòng.
   - `Products.InStock` và `ProductVariants.StockQuantity` chỉ là bản phản chiếu. Với sản phẩm có dòng biến thể, `InStock` = tổng các dòng biến thể; dòng cấp sản phẩm cũ không được cộng (đã sửa trong tài liệu 09 §1).
   - 21 **không** sửa `InStock` hiện có, để giữ fingerprint. Bản phản chiếu tự đúng lại ở lần đặt/hủy/điều chỉnh đầu tiên.
   - Lọc `inStock` và cờ `isAvailable` tính theo dòng tồn, không theo cột phản chiếu.
4. **`InStock` trong `ProductDto` công khai vẫn được trả** để tương thích màn cũ. FE mới dùng `isAvailable`. Giá vốn (`CostPrice`) không có trong response công khai.
5. **Sắp xếp và lọc giảm giá.**
   - `sortBy=discount` và `sortBy=finalPrice` tính theo giá thật của biến thể đại diện.
   - Tham số cũ `minDiscount/maxDiscount` vẫn lọc theo cột `Products.Discount` (hành vi cũ).
6. **Giá khách vãng lai không đổi.** Chỉ tạm tính: không VAT, không phí ship, không áp mã. Thành viên: mã giảm giá, hạng thành viên, VAT 10%, phí ship như trước.
7. **`customPrice` bị bỏ qua.** Có ghi log cảnh báo.
8. **Đổi/trả không cộng kho tự động** (như trước). Chỉ hủy đơn mới hoàn kho.
9. **`IInventoryService` không còn handler nào dùng.** Vẫn đăng ký DI để tương thích.
10. **Ví:** trừ ví lỗi sau khi đã tạo đơn thì đơn tự hủy và hoàn kho, trả 422 `WalletPaymentFailed`. Không có cổng thanh toán bên ngoài nào được gọi.

## 6. Kiểm chứng (đã chạy thật)

### 6.1 Test tự động: `E-LaptopShop.Tests` (xUnit, mới, đã thêm vào `.sln`)
```powershell
dotnet test E-LaptopShop.Tests/E-LaptopShop.Tests.csproj -c Release
```
- Mỗi lần chạy tự tạo DB `ELS_Test_Unit_*` và `ELS_Test_Api_*` trên LocalDB, rồi xóa khi xong. Đặt `ELS_TEST_KEEP_DB=1` để giữ lại DB.
- Có chặn đích: chỉ chấp nhận server cục bộ và tên `ELS_Test_*`.
- API test dựng API trong tiến trình (TestServer, không mở cổng). Chuỗi kết nối bị ép về DB test và được kiểm tra trước khi chạy.

**Kết quả: 62 đạt, 2 bỏ qua** (E2E, chạy riêng ở 6.2). Nội dung:

| Nhóm | Test |
|---|---|
| Giá | Làm tròn đồng AwayFromZero; % chính xác tái tạo đúng giá bán; % làm tròn thì lệch (lý do không suy giá từ %); chuẩn hóa tiếng Việt |
| Catalog | "ban phim" tìm ra tên có dấu; mặc định laptop; lọc giá bán cuối theo biến thể; giảm giá áp một lần; không kết quả; phân trang không lặp/sót; danh mục con; lọc thuộc tính (Option từ thông số và biến thể, Boolean, Number); nhóm sai → 400; khách không xem được hàng ẩn; batch; danh mục ẩn; nhóm, cây, bộ lọc; so sánh (khác nhóm 422, quá 3 → 400, ẩn 404); chi tiết, trục biến thể; tìm nhanh; trang chủ ghi đúng nguồn "bán chạy"; sort theo % giảm thật và giá cuối (cột phản chiếu cố ý sai); lọc còn hàng theo dòng tồn |
| Đơn, kho | **3 đơn tranh 1 chiếc cuối: đúng 1 thành công, tồn = 0, không âm**; thiếu biến thể → 422; biến thể của sản phẩm khác; biến thể hết hàng; hàng ẩn không mua được; `Idempotency-Key` không trừ kho hai lần; **hủy đồng thời 2 lần: hoàn kho đúng 1 lần**, gọi hoàn kho lại = 0; giỏ: dòng kiểu cũ được làm mới giá, gộp giỏ báo dòng lỗi, thanh toán từ giỏ (giá, VAT, trừ kho, làm trống giỏ, phản chiếu tồn) |
| Quản trị (HTTP) | Quyền: ẩn danh 401, khách 403 với nhóm/giá/biến thể/kho, admin 200; nhóm: mã sai/trùng/`all`, không tắt được `laptop`, nhóm còn danh mục không xóa được; **tắt nhóm thì sản phẩm biến mất khỏi chi tiết, batch, danh sách và không đặt được, admin vẫn xem được, bật lại thì hiện lại**; danh mục con khác nhóm cha → 422, con thừa hưởng nhóm cha; thông số sai nhóm/kiểu/Option 2 giá trị/số vượt Max bị từ chối, ghi xong lọc công khai thấy ngay, có audit; biến thể: tạo kèm dòng tồn + lịch sử mở kho, tự mặc định, giá công khai đúng biến thể, `InStock` = tổng dòng biến thể, SKU trùng (không phân biệt hoa thường) 409, CompareAt < giá 400, xóa hẳn khi chưa phát sinh / ngừng bán khi có tồn; điều chỉnh kho theo biến thể (thiếu biến thể 422, biến thể sản phẩm khác 400, biến thể hết hàng thành mua được); giá: % > 100 → 400, giá cấp sản phẩm cho hàng có biến thể → 400, đổi giá thì giá cuối công khai đổi, có lịch sử giá đúng sản phẩm; giá biến thể; đánh dấu nổi bật hiện ở trang chủ |
| HTTP | Đăng nhập đúng/sai; `GetAllProducts?group=ban-phim&search=ban%20phim…` đúng hợp đồng, không lộ `costPrice`; nhóm sai → 400 có `errorCode`; hàng ẩn 404 với khách, 200 với admin; batch; quyền: ẩn danh 401, khách 403, admin 200; các endpoint Catalog; giỏ cũ (body không `variantId`) + đơn laptop + gửi lại cùng key + hủy/hoàn kho một lần; đơn khách bỏ qua `customPrice`; **OpenAPI sinh được và có đủ endpoint mới** |

### 6.2 E2E trên DB đã nâng cấp (21 apply + 22 seed)
```powershell
$env:ELS_E2E_DB = "ELS_Test_MG_Legacy"   # hoặc ELS_Test_MG_Fresh
dotnet test E-LaptopShop.Tests/E-LaptopShop.Tests.csproj -c Release --filter "FullyQualifiedName~UpgradedDbE2ETests"
```
Kết quả: **2/2 đạt trên cả `ELS_Test_MG_Legacy` và `ELS_Test_MG_Fresh`.**
- Đúng 16 SKU `DEMO-`.
- Từng sản phẩm, qua API: nhóm đúng; `finalPrice` = `price` và `listPrice` = `original` trong `gear-demo.json` (khớp từng đồng); còn hàng; ảnh `/images/market/<slug>.webp` trả 200 `image/webp`; chi tiết có thông số.
- Mỗi nhóm ≥ 4 sản phẩm và bộ lọc trả 200.
- "ban phim" ra 4 bàn phím demo.
- Màn laptop mặc định không lẫn hàng gear.
- Trang chủ có 5 kệ nhóm.

### 6.3 Script SQL trên LocalDB
| Kịch bản | Kết quả |
|---|---|
| A. Cài mới (`run-all` 00..20 → 21 → 22) | Guard của `run-all` chặn đúng (thiếu Env/Apply, sai tên DB). 21 dry-run: 0 mục chặn, DB không đổi. 21 apply: 63/63 đối tượng schema đã có; thêm 4 danh mục gốc, 22 thuộc tính, 26 giá trị, 37 binding; 968 `OrderItems.ProductName`. 22 lần 1: 147 dòng; **lần 2: 0 dòng**; đúng 16 SKU |
| B. Nâng cấp DB cũ (schema cũ + seed + biến thể thử + 1 dòng Sale dương) | 21 dry-run: cấu trúc và dữ liệu (dump 6458 dòng) y hệt sau rollback. 21 apply: checksum/hash Products không đổi, **vẫn 1380 laptop**, Id/slug/giá không đổi; diff dữ liệu chỉ có phần thêm + 1 dòng Sale đổi dấu. 22 hai lần: 147 → 0. Cấu trúc Legacy+21 = Fresh+21. Chạy 21 thêm lần nữa: 0 thay đổi |
| C. Đường bị chặn | 8 trường hợp (tồn âm + giỏ trùng, thiếu/sai Mode, thiếu Env, Env=Production, 22 trước 21, rollback thiếu Force, rollback DB chưa chạy 21): exit 1, DB không đổi |
| D. Rollback | Force=0: cấu trúc và dữ liệu **y hệt trước 21**. Có dữ liệu mới: Force=0 bị chặn (52211), DB không đổi; Force=1: gỡ, cấu trúc = schema cũ |

DB giữ lại để kiểm tra:
- `ELS_Test_MG_Fresh` và `ELS_Test_MG_Legacy`: đều đã chạy 21 + 22. Demo ProductId 1398–1413.
- `ELS_Test_MG_SeedCheck`: schema mới + seed, chưa chạy 21. Có thể xóa.

### 6.4 Build
```powershell
dotnet build E-LaptopShop/E-LaptopShop.csproj -c Release   # 0 lỗi
```
Dùng `-c Release` vì Visual Studio đang khóa thư mục Debug khi API chạy.

## 7. Chưa chạy / chưa làm và lý do

| Việc | Lý do |
|---|---|
| Chạy 21/22 trên Azure | Yêu cầu cấm chạy vào Azure/DB dùng chung. Người vận hành tự chạy theo mục 1 |
| Triển khai production | Ngoài phạm vi, theo yêu cầu |
| Sửa FE | Chỉ làm khi được yêu cầu; hướng dẫn ở tài liệu 11 |
| Cổng thanh toán | Không gọi trong test. Test chỉ dùng COD/ví nội bộ |
| Kiểm thử tải trên dữ liệu thật | Chỉ đo trên LocalDB (1396 sản phẩm). Chưa đo trên Azure |
| Đổi/trả tự cộng kho | Giữ hành vi cũ, cần quyết định nghiệp vụ |

## 8. Rủi ro đã đánh giá (GitNexus impact)

- **`StockLedger.GetOrCreateAsync`: HIGH.** Được dùng bởi `InventoryAdminService.AdjustAsync`/`UpdateSettingsAsync` và `PurchasingService.ReceiveAsync`. Chữ ký giữ nguyên, chỉ thêm tham số tùy chọn `variantId`; nhập hàng/điều chỉnh cũ chạy như trước.
- **`InventoryAdminService.ProjectInventory` và `InventoryListItemDto`: HIGH.** Dùng chung cho danh sách kho, chi tiết, gợi ý nhập, điều chỉnh, cài đặt. Chữ ký giữ nguyên; DTO chỉ thêm trường. Màn kho FE cũ đọc các trường cũ như trước.
- Các handler đơn, giỏ và sản phẩm: LOW. Mỗi handler chỉ có controller tương ứng gọi trực tiếp.
- `ProductsController.GetPriceHistory`: LOW. Sửa lỗi có từ trước: sản phẩm #1 từng lẫn lịch sử giá của #12, #13...
- Cần lưu ý khi review:
  - `UpdateOrderStatusCommandHandler` giờ trả 409 `ORDER_STATUS_CHANGED` nếu trạng thái đã bị người khác đổi trước.
  - `CancelOrder` trả 400 khi đơn đã bị hủy hoặc không còn ở trạng thái hủy được.
