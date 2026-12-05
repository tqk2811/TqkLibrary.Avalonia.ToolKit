# Backlog TqkLibrary.Avalonia.ToolKit

Việc còn treo / nên làm. Mục `[Cao]` xếp đầu. Xử lý xong thì xoá mục trong cùng commit với bản sửa.

### [Vừa] `BaseCommand.Execute` là `async void`, exception làm crash app (cần quyết)

- **Vấn đề**: lỗi trong `Func<Task>` lan ra `async void` → unhandled trên UI thread. Gọi `Execute` khi lệnh đang khoá (`LockButton` ném `InvalidOperationException`) cũng crash như vậy. Phần finalizer `ButtonDisposable` đã sửa (2026-12-06).
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Commands/BaseCommand.cs` (`Execute` của `BaseCommand` và `BaseCommand<TParam>`).
- **Vì sao**: cần quyết hướng xử lý: thêm sự kiện/handler lỗi công khai (vd `static event Action<Exception>? UnhandledException`) hay giữ nguyên để lỗi nổi lên `Dispatcher.UnhandledException`; `Execute` khi đang khoá nên bỏ qua im lặng.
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

### [Vừa] `SaveStorageObservableCollection`: nạp lỗi hoặc thêm phần tử trước khi `PreLoad` xong làm mất dữ liệu đã lưu

- **Vấn đề**: constructor chạy `_ = PreLoad()` không chờ. Nếu người dùng `Add` trước khi `PreLoad` xong thì `Load` gọi `Clear()` xoá mất phần tử vừa thêm. Nếu `GetAsync` ném (JSON hỏng, file bị khoá) thì lỗi chỉ `Debug.WriteLine`, collection rỗng, và lần `Add` đầu tiên sẽ lưu đè file bằng danh sách chỉ có phần tử mới.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/ObservableCollections/SaveStorageObservableCollection.cs:30`, `:60-72`; `TqkLibrary.Avalonia.ToolKit/Collections/ObservableCollections/SaveObservableCollection.cs:73`.
- **Vì sao**: mất dữ liệu người dùng âm thầm. Sửa: lộ `Task` nạp ra ngoài (vd `Loaded`) và chặn lưu cho tới khi nạp thành công; nạp lỗi thì không ghi đè file (hoặc sao lưu file cũ).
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

### [Thấp] `AsyncCollection.FetchPageAsync` ném `KeyNotFoundException` khi nguồn trả quá `PageSize` phần tử

- **Vấn đề**: vòng `foreach (var data in datas)` tăng `indexInPage` không chặn, `Items` chỉ có khoá `0..PageSize-1`.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/Collections/AsyncCollections/AsyncCollection.cs:312-319`.
- **Vì sao**: một `IRemoteDataReadonly` cài sai làm page fetch faulted mãi (lỗi bị nuốt). Sửa: `datas.Take(PageSize)` hoặc ném lỗi rõ nghĩa.
- **Ngày ghi**: 2026-11-30

### [Thấp] `TrueThreadInvokeAsync` bỏ qua `cancellationToken` khi đã ở UI thread

- **Vấn đề**: nhánh `CheckAccess()` gọi thẳng `action`/`func`, không kiểm `cancellationToken`, trong khi nhánh `Dispatcher.InvokeAsync` có hủy.
- **Vị trí**: `TqkLibrary.Avalonia.ToolKit/TqkLibraryAvaloniaExtensions.cs:32-35`, `:58-61`.
- **Vì sao**: hành vi hủy khác nhau tuỳ thread gọi. Sửa: `cancellationToken.ThrowIfCancellationRequested()` trước khi invoke.
- **Ngày ghi**: 2026-11-30
