<#
  Tạo toàn bộ schema + seed dữ liệu lên một database RỖNG (Azure SQL hoặc SQL Server/LocalDB).

  00_schema_full.sql được sinh từ EF model hiện tại:
      dotnet ef dbcontext script --project E-LaptopShop.Infra --startup-project E-LaptopShop -o Database/00_schema_full.sql
  (đã gồm mọi bảng mà 12/14/15/16/16b và Migrations/*.sql tạo, nên không cần chạy lại các file đó).
  Khi đổi entity, sinh lại file này bằng lệnh trên.

  Ví dụ:
    .\Database\run-all.ps1 -Server db1234.public.databaseasp.net -Database db1234 -User db1234   # MonsterASP
    .\Database\run-all.ps1 -Server myserver.database.windows.net -Database laptopshop -User sqladmin
    .\Database\run-all.ps1 -Server "(localdb)\MSSQLLocalDB" -Database ELaptopShopDb -Trusted

  Mật khẩu: script hỏi khi chạy, hoặc đặt sẵn biến môi trường SQLCMDPASSWORD.

  Sau khi chạy xong: đăng nhập admin@elaptopshop.com / customer@elaptopshop.com, mật khẩu Test@123
  (18_seed_users_orders.sql tạo sẵn; DbInitializer sẽ bỏ qua vì đã có user).
  Nhân viên theo vai trò (cùng mật khẩu): manager, sales, warehouse, support, it, kiemkho, noidung @elaptopshop.com.
  Quyền mặc định của từng vai trò được API nạp vào bảng RolePermissions ở lần khởi động đầu tiên.

  Đa ngành hàng (docs/09_MULTI_GROUP_CATALOG_DESIGN.md), chạy SAU các file trên:
    21_catalog_multigroup.sql — mặc định chỉ DRY-RUN (chạy rồi ROLLBACK). Thêm -Apply để COMMIT
                                (script chạy dry-run trước, đạt mới apply). DB mới từ 00: chỉ thêm dữ liệu cấu hình.
    22_seed_gear_demo.sql     — 16 sản phẩm demo (PC/ghế/chuột/bàn phím). CHỈ khi có cả -SeedDemo, -Apply
                                và -Env Development. Không bao giờ chạy mặc định.
    Ví dụ (LocalDB, không hỏi lại tên DB):
      .\Database\run-all.ps1 -Server "(localdb)\MSSQLLocalDB" -Database ELaptopShopDb -Trusted -Apply -SeedDemo -Env Development -ConfirmTarget ELaptopShopDb

  Xác nhận đích: script in Server/Database rồi yêu cầu gõ lại tên database (hoặc truyền -ConfirmTarget <tên DB>
  cho lần chạy không tương tác). Sai tên → dừng, chưa chạy gì.

  DB đã chạy run-all trước đây (ví dụ Azure): KHÔNG chạy lại script này, chỉ chạy thêm 19 rồi 20:
      sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -i .\Database\19_rbac_stocktake.sql
      sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -i .\Database\20_seed_staff_suppliers_posts.sql
  rồi nâng cấp đa ngành hàng (backup trước; xem đầu file 21): Mode=dryrun → đọc báo cáo → Mode=apply
      sqlcmd -S <server> -d <db> -U <user> -N -l 120 -f 65001 -I -b -v Mode=dryrun -i .\Database\21_catalog_multigroup.sql
  Gỡ: .\Database\21_catalog_multigroup_rollback.sql (-v Mode=dryrun|apply Force=0|1).
#>
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][string]$Database,
    [string]$User,
    [switch]$Trusted,
    [switch]$TrustServerCertificate,
    [switch]$Apply,                          # 21: COMMIT (mặc định chỉ dry-run)
    [switch]$SeedDemo,                       # 22: seed demo — cần thêm -Apply và -Env Development
    [Alias('Env')][string]$Environment,      # phải là Development khi -SeedDemo
    [string]$ConfirmTarget                   # tên database gõ lại để xác nhận đích (bỏ trống → hỏi)
)

$ErrorActionPreference = 'Stop'

if ($SeedDemo -and $Environment -ne 'Development') {
    throw "-SeedDemo chỉ chạy với -Env Development (đang là '$Environment'). Seed demo không dành cho Staging/Production."
}
if ($SeedDemo -and -not $Apply) {
    throw '-SeedDemo cần -Apply: 22_seed_gear_demo.sql yêu cầu 21_catalog_multigroup.sql đã được apply.'
}

# Thứ tự đã test trên DB rỗng: 0 lỗi.
$files = @(
    '00_schema_full.sql',
    'Migrations\add_order_columns_indexes.sql',
    '09_seed_data.sql',                       # 1303 sản phẩm Kaggle + brands, categories, specs, inventories
    '10_seed_products_2026.sql',              # 50 sản phẩm 2025-2026
    '11_seed_manual_23products.sql',          # 23 sản phẩm flagship
    '13_seed_attributes.sql',                 # thuộc tính biến thể (RAM, SSD, ...)
    'Migrations\2026_05_29_Seed_LoyaltyTiers.sql',
    '17_seed_product_images.sql',             # 3 ảnh / sản phẩm (link Unsplash, Pexels)
    '18_seed_users_orders.sql',               # nhân viên, 600 khách, ~13 tháng đơn hàng, ví, điểm, bảo hành, đánh giá
    '19_rbac_stocktake.sql',                  # DB mới: không đổi gì (00 đã có bảng); giữ để chạy giống Azure
    '20_seed_staff_suppliers_posts.sql'       # IT / kiểm kho / nội dung, nhà cung cấp, phiếu nhập, kiểm kho, blog
)

# Xác nhận đích TRƯỚC khi kết nối/hỏi mật khẩu
Write-Host "Đích  : Server = $Server ; Database = $Database" -ForegroundColor Cyan
Write-Host ("Kế hoạch: 00..20 (DB phải rỗng) → 21 {0}{1}" -f $(if ($Apply) { 'dry-run + APPLY' } else { 'chỉ DRY-RUN' }),
    $(if ($SeedDemo) { ' → 22 seed demo (Development)' } else { '' })) -ForegroundColor Cyan
if (-not $ConfirmTarget) { $ConfirmTarget = Read-Host "Gõ lại tên database ('$Database') để tiếp tục" }
if ($ConfirmTarget -cne $Database) {
    throw "Xác nhận đích không khớp ('$ConfirmTarget' ≠ '$Database'). Dừng, chưa chạy gì."
}

$common = @('-S', $Server, '-d', $Database, '-f', '65001', '-I', '-b', '-l', '60')
$isLocal = $Server -match '^(\(localdb\)|localhost|\.|127\.0\.0\.1)'
if (-not $isLocal) { $common += '-N' }                     # server từ xa: bắt buộc mã hoá TLS
# MonsterASP hướng dẫn TrustServerCertificate=True cho kết nối từ xa
if ($TrustServerCertificate -or $Server -like '*.databaseasp.net*') { $common += '-C' }

$weSetPassword = $false
if ($Trusted) {
    $common += '-E'
} else {
    if (-not $User) { throw 'Cần -User <sql login> hoặc -Trusted (Windows auth).' }
    if (-not $env:SQLCMDPASSWORD) {
        $sec = Read-Host "Mật khẩu cho $User" -AsSecureString
        # Truyền qua biến môi trường để mật khẩu không nằm trên command line
        $env:SQLCMDPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR(
            [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec))
        $weSetPassword = $true
    }
    $common += @('-U', $User)
}

try {
    # Azure SQL serverless free tier tự pause khi rảnh: lần kết nối đầu có thể lỗi trong lúc DB đang resume.
    $ok = $false
    for ($i = 1; $i -le 6 -and -not $ok; $i++) {
        $count = sqlcmd @common -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0" 2>&1
        if ($LASTEXITCODE -eq 0) { $ok = $true }
        elseif ("$count" -match '40615|is not allowed to access the server') {
            throw "IP của bạn chưa được mở firewall. Vào SQL server > Security > Networking > 'Add your client IPv4 address' > Save, rồi chạy lại."
        }
        elseif ("$count" -match '18456|Login failed') {
            # Không thử lại: host có thể chặn IP (MonsterASP: 24 giờ) sau vài lần đăng nhập sai
            throw "Sai user hoặc mật khẩu: $($count | Select-Object -First 1)"
        }
        else {
            Write-Host "Chưa kết nối được (lần $i/6), có thể DB đang resume hoặc IP chưa được mở firewall..." -ForegroundColor Yellow
            Write-Host "  $($count | Select-Object -First 2)"
            Start-Sleep -Seconds 20
        }
    }
    if (-not $ok) { throw 'Không kết nối được. Kiểm tra firewall (Networking > Add your client IPv4) và user/password.' }

    if ([int]("$count".Trim()) -gt 0) {
        throw "Database '$Database' đã có $("$count".Trim()) bảng. Script này chỉ dành cho DB rỗng: tạo DB mới hoặc xoá bảng trước."
    }

    foreach ($f in $files) {
        $path = Join-Path $PSScriptRoot $f
        Write-Host ("-> {0,-45}" -f $f) -NoNewline
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $out = sqlcmd @common -i $path 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            Write-Host ' LỖI' -ForegroundColor Red
            Write-Host $out
            throw "Dừng tại $f"
        }
        Write-Host (" OK ({0:N1}s)" -f $sw.Elapsed.TotalSeconds) -ForegroundColor Green
    }

    # Đa ngành hàng: 21 dry-run (luôn) → 21 apply (-Apply) → 22 demo (-SeedDemo -Env Development).
    # Báo cáo đầy đủ ghi ra file log UTF-8 (sqlcmd -o); màn hình chỉ in các dòng kết luận.
    $steps = @(@{ File = '21_catalog_multigroup.sql'; Vars = @('Mode=dryrun'); Tag = '21-dryrun' })
    if ($Apply)    { $steps += @{ File = '21_catalog_multigroup.sql'; Vars = @('Mode=apply');      Tag = '21-apply' } }
    if ($SeedDemo) { $steps += @{ File = '22_seed_gear_demo.sql';     Vars = @('Env=Development'); Tag = '22-seed' } }
    foreach ($s in $steps) {
        $path = Join-Path $PSScriptRoot $s.File
        $log = Join-Path ([IO.Path]::GetTempPath()) ("run-all_{0}_{1}.log" -f ($Database -replace '[^\w-]', '_'), $s.Tag)
        Write-Host ("-> {0,-45}" -f "$($s.File) [$($s.Tag)]") -NoNewline
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $vargs = @(); foreach ($v in $s.Vars) { $vargs += @('-v', $v) }
        sqlcmd @common @vargs -i $path -o $log
        $rc = $LASTEXITCODE
        $lines = if (Test-Path $log) { Get-Content $log -Encoding UTF8 } else { @() }
        if ($rc -ne 0) {
            Write-Host ' LỖI' -ForegroundColor Red
            $lines | Select-Object -Last 40 | ForEach-Object { Write-Host "   $_" }
            throw "Dừng tại $($s.File) [$($s.Tag)] — báo cáo đầy đủ: $log"
        }
        Write-Host (" OK ({0:N1}s)" -f $sw.Elapsed.TotalSeconds) -ForegroundColor Green
        $lines | Where-Object { $_ -match 'DRY-RUN:|APPLY:|Hậu kiểm|KIỂM TRA|^OK:|Tổng dòng thêm' } | ForEach-Object { Write-Host "   $_" }
        Write-Host "   (log: $log)"
    }
    if (-not $Apply) {
        Write-Host "`n21 mới chạy DRY-RUN (không đổi gì). Chạy lại với -Apply để áp dụng dữ liệu cấu hình đa ngành hàng." -ForegroundColor Yellow
    }

    Write-Host "`nSố dòng theo bảng:" -ForegroundColor Cyan
    sqlcmd @common -W -s ' | ' -Q "SET NOCOUNT ON; SELECT t.name AS [table], SUM(p.rows) AS [rows] FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1) GROUP BY t.name HAVING SUM(p.rows) > 0 ORDER BY t.name"
    Write-Host "`nXong. Đăng nhập admin@elaptopshop.com hoặc customer@elaptopshop.com, mật khẩu Test@123." -ForegroundColor Green
}
finally {
    if ($weSetPassword) { Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue }
}
