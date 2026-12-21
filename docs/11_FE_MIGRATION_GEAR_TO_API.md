# 11 · Chuyển FE từ "Gear demo" sang API catalog

**Viết cho:** dev frontend của `fe-LaptopShop/app`.
**Phạm vi:** việc phía FE cần làm để bỏ dữ liệu cứng của `/gear/:group` và chuyển sang API. Tài liệu này không sửa FE. Chỉ làm khi chủ dự án yêu cầu.
**Hợp đồng backend:** [09_MULTI_GROUP_CATALOG_DESIGN.md](09_MULTI_GROUP_CATALOG_DESIGN.md). Request mẫu ở [http/catalog-multigroup.http](http/catalog-multigroup.http).

## 0. Hiện trạng FE (chỉ đọc, ngày 2026-12-18)

| Chỗ | Đang làm gì | Vấn đề |
|---|---|---|
| `src/pages/public/market/gear.ts` | 16 sản phẩm viết cứng. `showGear = DEV \|\| VITE_GEAR_DEMO === "true"`. Có `discountOf` (làm tròn %) và `matchGear` (tìm phía client) | Không có ID thật, giá không do server tính |
| `GearCatalog.tsx` | `/gear/:group`, chi tiết dạng dialog, **giỏ demo trong `sessionStorage["laptopshop:gear-preview"]`** | Giỏ demo không thể đặt hàng thật, nhưng cũng không bị chặn |
| `Market.tsx`, `ShopSearch.tsx`, `PublicFooter.tsx` | Kệ và link nhóm, gợi ý tìm kiếm từ `matchGear` | |
| `utils/guestCart.ts` + `AuthContext.mergeGuestCart` | Giỏ khách `[{productId, quantity}]`. Đăng nhập thì gọi `addItem` cho từng dòng | Không có `variantId`, lỗi bị nuốt |
| `utils/format.ts → computeDiscountPrice` | `price × (1 − discount/100)`, không làm tròn | Không dùng để hiển thị số tiền phải trả |

## 1. Nguyên tắc

1. **Số tiền khách trả = `finalPrice`** do API trả về. Giá gạch = `listPrice`. Nhãn "-x%" dùng `discountPercent` (số nguyên, chỉ để hiển thị).
   - Không tự tính giá từ `price`/`discount`.
   - Với sản phẩm có biến thể, API vẫn đặt `price` = giá niêm yết và `discount` = % chính xác. Nhờ vậy màn cũ tính ra đúng `finalPrice`, nhưng code mới không nên dựa vào cách này.
2. **Sản phẩm có biến thể:**
   - Gửi `variantId` khi thêm vào giỏ và khi đặt hàng.
   - Nếu `hasVariants && defaultVariantId == null`, bắt khách chọn phiên bản. Server trả 422 *"Vui lòng chọn phiên bản"* nếu thiếu.
3. **Không bao giờ** dùng giỏ demo hay dữ liệu `gear.ts` để tạo đơn.
4. Mã lỗi đọc từ envelope `{ success, statusCode, errorCode, message, context, errors }`:
   - `OUT_OF_STOCK` (409): `context.available` là số còn lại
   - `NotPurchasable` (422)
   - `ORDER_STATUS_CHANGED` (409)
   - `DEADLOCK` (409): thử lại

## 2. Bảng đổi

| FE cũ | API mới |
|---|---|
| `sections` (4 nhóm cứng) | `GET /api/v1/Catalog/groups` → `[{ id, code, name, icon, displayOrder, productCount }]`. Các code: `laptop`, `pc`, `ghe-gaming`, `chuot`, `ban-phim` |
| `gear.filter(g => g.group === x)` | `GET /api/v1/Products/GetAllProducts?group=x&isActive=true&pageNumber=1&pageSize=12` |
| `/gear/all` | Như trên với `group=all`. **Nếu thiếu `group` và có `isActive=true`, API mặc định chỉ trả laptop** (để màn laptop cũ không đổi) |
| `matchGear(q)` | Trang kết quả: `GetAllProducts?group=all&search=q`. Ô gợi ý: `GET /api/v1/Catalog/search/quick?q=&limit=8` → `items` + số kết quả theo nhóm (`groups`). Tìm có/không dấu đều được |
| Sắp xếp "Giá thấp trước" | `sortBy=finalPrice&isAscending=true` |
| Sắp xếp "Giảm nhiều nhất" | `sortBy=discount&isAscending=false` (theo % thật, không phải % làm tròn) |
| Lọc (chưa có) | `GET /api/v1/Catalog/filters?group=x` → khoảng giá, thương hiệu, thuộc tính. Gửi lại dạng `finalPriceMin`, `finalPriceMax`, `brandId`, `attr=code:slug1,slug2`, `attr=code:min-max`, `attr=code:true`, `onSale=true`, `inStock=true` |
| `item.specs` | `specSummary: string[]` trên thẻ, `specs` (đầy đủ, có `section`) ở trang chi tiết |
| `item.image` (`/images/market/x.webp`) | `imageUrl` / `images` trên sản phẩm, đường dẫn tương đối. Ghép base URL bằng `getImageUrl` như ảnh laptop |
| `item.price` / `item.original` | `finalPrice` / `listPrice` (với biến thể thì đọc từ `variants[i]`) |
| `discountOf(item)` | `discountPercent` |
| `GearDetail` (dialog) | `GET /api/v1/ProductDetail/by-slug/{slug}` hoặc `/{id}`. Có `variants`, `variantAxes` (dựng nút chọn), `specs`, `breadcrumb`, `groupCode`, `isAvailable` |
| (chưa có) | Liên quan: `GET /api/v1/Catalog/products/{id}/related`. So sánh: `GET /api/v1/Catalog/compare?ids=1,2,3` (tối đa 3, cùng nhóm, khác nhóm thì 422). Trang chủ: `GET /api/v1/Catalog/home` |
| Kệ trang chủ (`GearShelves`, `Market`) | `GET /api/v1/Catalog/home?days=30&limit=8` → `groups[]` (mỗi nhóm có `products`), `featured`, `onSale`, `bestSellers`. **Tiêu đề lấy theo `title`**: khi chưa đủ dữ liệu bán, `source` = `featured`/`newest` và tiêu đề đổi theo. Không tự ghi cứng "Bán chạy" |
| Giỏ demo (`sessionStorage`) | **Xóa.** Dùng giỏ thật (mục 3) |

Link cũ `/gear/<group>?item=<demo-slug>` (ví dụ `ban-phim-1`) có thể chuyển hướng như sau:
- Gọi `search/quick?q=DEMO-BAN-PHIM-1` (SKU demo = `DEMO-` + slug demo viết hoa).
- Hoặc đơn giản chuyển về trang nhóm `/products?group=ban-phim`.

## 3. Giỏ hàng

**Khách chưa đăng nhập (localStorage):**
- Đổi kiểu dòng thành `{ productId, variantId?: number | null, quantity }`. Dòng cũ không có `variantId` vẫn hợp lệ.
- Hiển thị: `POST /api/v1/Products/batch { ids }`, tối đa 100.
  - API bỏ qua sản phẩm ẩn hoặc không tồn tại; FE nên loại dòng tương ứng.
  - Mỗi sản phẩm có `variants[]` với `finalPrice` và `isAvailable`, nên lấy giá của biến thể đã chọn.

**Đăng nhập:**
- Thay vòng lặp `addItem` trong `mergeGuestCart` bằng **một** lời gọi `POST /api/v1/ShoppingCart/merge` với body là mảng `[{ productId, variantId, quantity }]`.
- Kết quả trả về `{ cart, issues[] }`. Mỗi issue có `productId`, `variantId`, `requestedQuantity`, `acceptedQuantity`, `reason`. Hiện các issue cho khách thay vì nuốt lỗi.
- Chỉ xóa `guest_cart` khi lời gọi thành công.

**Thêm dòng:** `POST /api/v1/ShoppingCart/items { productId, variantId, quantity }` (`cartApi.addItem` cần thêm tham số `variantId`).
- 409 `OUT_OF_STOCK`: báo số còn lại.
- 422: yêu cầu chọn phiên bản.

**Xem giỏ:** `GET /api/v1/ShoppingCart`. Mỗi dòng có thêm:
- `variantId`, `variantName`, `sku`, `groupCode`
- `listPrice`, `discountPercent`
- `isAvailable`, `availableQuantity`, `unavailableReason`

`unitPrice` luôn là giá hiện tại. Nếu có dòng `isAvailable = false`, chặn nút thanh toán.

## 4. Đặt hàng

- Body cũ vẫn chạy. Thêm `variantId` vào từng item khi đặt không qua giỏ. `customPrice` bị bỏ qua, giá do server tính.
- Gửi header **`Idempotency-Key`**: một chuỗi ngẫu nhiên (8–64 ký tự, gồm `A-Z a-z 0-9 - _ : .`), tạo **một lần cho mỗi lần bấm "Đặt hàng"**. Khi bấm lại hoặc mạng chập chờn, gửi đúng key cũ thì API trả về đơn đã tạo, không trừ kho lần hai.
  - Thành viên: `POST /api/v1/Orders`
  - Khách: `POST /api/v1/Orders/guest`
- Lỗi cần xử lý:
  - 409 `OUT_OF_STOCK` (kèm `context`)
  - 422 `NotPurchasable` (cập nhật lại giỏ)
  - 422 `InvalidCoupon`
  - 409 `DEADLOCK` (thử lại cùng key)

## 5. Tắt demo

1. Xóa `VITE_GEAR_DEMO` khỏi mọi `.env*` và cấu hình build. Lưu ý `showGear` hiện **luôn bật khi `DEV`**, nên phải sửa điều kiện này hoặc gỡ hẳn module.
2. Gỡ:
   - `gear.ts` (hoặc chỉ giữ `sections` làm icon, ánh xạ theo `code`)
   - giỏ demo trong `GearCatalog.tsx`
   - link "Giỏ demo" trong `Market.tsx`
   - nhánh `matchGear` trong `ShopSearch.tsx`
3. Route `/gear/:group` chuyển hướng sang trang danh sách dùng API, ví dụ `/products?group=:group`. Bỏ chữ "Demo" trên giao diện.
4. Ảnh `public/images/market/*.webp` phía FE không còn cần, vì API phục vụ `/images/market/*.webp` từ `wwwroot`.

## 6. Kiểm tra sau khi chuyển

- [ ] `/products?group=ban-phim`, gõ "ban phim" (không dấu): ra bàn phím, `totalCount` đúng.
- [ ] Lọc giá, hết kết quả hiện trạng thái rỗng, phân trang không lặp dòng.
- [ ] Giá thẻ, giá chi tiết, giá trong giỏ và giá trong đơn **bằng nhau** (đều là `finalPrice`).
- [ ] Sản phẩm nhiều biến thể bắt chọn phiên bản. Biến thể hết hàng bị khóa nút.
- [ ] Đăng nhập với giỏ khách có cả dòng lỗi: hiện danh sách issue, phần còn lại được gộp.
- [ ] Bấm "Đặt hàng" hai lần nhanh: chỉ một đơn.
- [ ] Trang laptop cũ (không truyền `group`) hiển thị y như trước.
