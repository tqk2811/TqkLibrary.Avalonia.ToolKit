# Backlog TqkLibrary.Avalonia.ToolKit

Việc còn treo / nên làm. Mục `[Cao]` xếp đầu. Xử lý xong thì xoá mục trong cùng commit với bản sửa.

### [Vừa] `BaseNavigationService.Next()` xoá theo `_back.Count` thay vì `_next.Count`

- **Vấn đề**: `_next.RemoveAt(_back.Count - 1)` sau khi lấy `_next.Last()`.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Services/BaseNavigationService.cs:83`.
- **Vì sao**: xoá nhầm phần tử hoặc ném `ArgumentOutOfRangeException` (vd `_back` rỗng → `RemoveAt(-1)`); lịch sử Back/Next hỏng.
- **Ngày ghi**: 2026-11-30

### [Vừa] `MenuViewModelBase`: gỡ menu con luôn ném `NotImplementedException`

- **Vấn đề**: `Childs_OnItemRemoved` đặt `Parent = null` rồi luôn `throw new NotImplementedException()`.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/ViewModels/MenuViewModelBase.cs:40-50`.
- **Vì sao**: mọi `Childs.Remove/Clear` làm crash (handler chạy trong `OnCollectionChanged`).
- **Ngày ghi**: 2026-11-30

### [Vừa] `SetClipboardCommand` kiểm quyền Read cho thao tác ghi

- **Vấn đề**: xin quyền `Write = true` nhưng điều kiện gọi `SetTextAsync` lại là `Permission.Read == true`.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Commands/SetClipboardCommand.cs:30-36`.
- **Vì sao**: môi trường chỉ cấp quyền ghi (trình duyệt) không bao giờ copy được.
- **Ngày ghi**: 2026-11-30

### [Vừa] `BrowserClipboardService.RequestPermissionAsync` gán kết quả quyền đọc vào biến quyền ghi

- **Vấn đề**: `isCanWrite = await requestReadPermissions();`; `isCanRead` không bao giờ được gán nên `Read` luôn `false`.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit.Browser/Services/BrowserClipboardService.cs:40-43`.
- **Vì sao**: kết quả xin quyền sai; kết hợp lỗi `SetClipboardCommand` ở trên.
- **Ngày ghi**: 2026-11-30

### [Vừa] `DesktopDataStorageService._cache` là static, khoá chỉ theo tên file

- **Vấn đề**: cache dùng chung mọi instance, key là tên file (không gồm `_dir`).
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit.Desktop/Services/DesktopDataStorageService.cs:33`, `:39`, `:47-50`.
- **Vì sao**: hai service trỏ hai thư mục khác nhau đọc nhầm dữ liệu của nhau.
- **Ngày ghi**: 2026-11-30

### [Vừa] `SaveStorageObservableCollection`: debounce 0.5 ms và các lần lưu có thể chạy song song, ghi đè lẫn nhau

- **Vấn đề**: `new System.Timers.Timer(0.5)` là 0.5 **ms**; `_timer_Elapsed` là `async void`, nhiều lần Elapsed có thể cùng chạy `SetAsync` đồng thời (timer được Start lại khi lần trước còn chờ I/O), thứ tự hoàn tất không bảo đảm. Handler đọc lại field `_datas` thay vì biến cục bộ `datas`. `Dispose` không flush lần lưu chờ.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/ObservableCollections/SaveStorageObservableCollection.cs:26`, `:32-35`, `:44-58`.
- **Vì sao**: snapshot cũ có thể ghi đè snapshot mới; `DesktopDataStorageService.SetAsync` mở cùng file song song → `IOException` (bị nuốt vào `Debug.WriteLine`).
- **Ngày ghi**: 2026-11-30

### [Vừa] `SaveObservableCollection.Load` không chặn sự kiện lưu

- **Vấn đề**: `Load` gọi `Clear()` + `Add()` từng phần tử mà không dùng `GetLockLoader()`, nên `OnCollectionChanged` bắn `OnSave` cho mỗi phần tử (lần đầu với danh sách rỗng).
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/ObservableCollections/SaveObservableCollection.cs:65-78`, `:170-185`.
- **Vì sao**: N lần lưu khi nạp; với `SaveStorageObservableCollection` có thể lưu danh sách rỗng/dở dang ngay lúc nạp từ storage.
- **Ngày ghi**: 2026-11-30

### [Vừa] `BaseCommand.Execute` là `async void`, exception làm crash app; finalizer `ButtonDisposable` có thể ném

- **Vấn đề**: lỗi trong `Func<Task>` lan ra `async void` → unhandled trên UI thread. `~ButtonDisposable()` gọi `_ForceRelease()` có thể `throw InvalidOperationException` trên finalizer thread (vd ctor ném vì đã khoá, finalizer của object dở dang lại mở khoá của người giữ trước).
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Commands/BaseCommand.cs:64-76`, `:97-117`, `:151-163`.
- **Vì sao**: exception trên finalizer thread kết thúc process.
- **Ngày ghi**: 2026-11-30

### [Vừa] `EnumBooleanConverter` giữ trạng thái trong instance converter

- **Vấn đề**: `CurrentValue`/`CurrentUlongValue` lưu giá trị lần `Convert` gần nhất; `ConvertBack` dựa vào đó.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Converters/EnumBooleanConverter.cs:22-23`, `:57-91`.
- **Vì sao**: converter thường khai báo một lần làm resource và dùng cho nhiều binding → `ConvertBack` của binding này dùng giá trị của binding khác, ghi sai flag.
- **Ngày ghi**: 2026-11-30

### [Vừa] `AsyncCollection.Count` bắn `FetchCountAsync` mới mỗi lần đọc khi chưa có count

- **Vấn đề**: khi `_count == -1`, mỗi lần đọc `Count` gọi `Task.Run(FetchCountAsync)`; UI đọc `Count` rất nhiều lần lúc binding. `_count` được ghi từ thread pool, ngoài dispatcher, trước khi `Reset` được bắn.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/AsyncCollections/AsyncCollection.cs:157-169`, `:291-300`.
- **Vì sao**: nhiều request count trùng tới remote; UI có thể thấy `Count` đổi trước thông báo `CollectionChanged`.
- **Ngày ghi**: 2026-11-30

### [Thấp] `ImageSourceAttribute` không dispose stream khi nạp SVG

- **Vấn đề**: nhánh SVG `SvgSource.LoadFromStream(stream)` không đóng `stream` (nhánh Bitmap có `finally`).
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Attributes/ImageSourceAttribute.cs:45-53`.
- **Vì sao**: rò handle file (`File.OpenRead`) mỗi lần lấy icon.
- **Ngày ghi**: 2026-11-30

### [Thấp] `LimitObservableCollection` ghi file đồng bộ trên UI thread và chỉ cắt khi `Count == Limit`

- **Vấn đề**: mỗi `InsertItem` mở/ghi/đóng file log đồng bộ; điều kiện `this.Count == this.Limit` không cắt khi `Limit` bị giảm xuống dưới `Count` lúc chạy.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit.Desktop/Collections/ObservableCollections/LimitObservableCollection.cs:60-61`, `:89`.
- **Vì sao**: giật UI khi log dày; danh sách vượt giới hạn.
- **Ngày ghi**: 2026-11-30

### [Thấp] Dọn `AsyncCollection.RequestPage`

- **Vấn đề**: biến `isShouldFetch` được tính nhưng không dùng; lỗi fetch trang (task faulted) không được log/quan sát.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/AsyncCollections/AsyncCollection.cs:252-265`.
- **Vì sao**: code chết, lỗi remote bị che.
- **Ngày ghi**: 2026-11-30
