using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Blockx.Native;

namespace Blockx.Services
{
    /// <summary>
    /// Öffnet das Teilen-Fenster von Windows (mit „Link zu Windows“, Apps und Geräten) über die offizielle
    /// Schnittstelle (DataTransferManager). Sie wird hier direkt über COM angesprochen: Die fertige Bibliothek von
    /// Microsoft wäre 24 MB groß. Kennungen und Reihenfolge der Methoden stammen aus den Windows-Metadaten.
    /// </summary>
    internal static class WindowsShare
    {
        private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(20);

        /// <summary>Letzter Vorgang: Windows holt die Dateien erst nach der Auswahl ab, bis dahin nicht freigeben.</summary>
        private static Session? _session;

        /// <summary>Zeigt das Teilen-Fenster beim Block (UI-Thread). Liefert null oder den Grund, warum es nicht geht.</summary>
        public static async Task<string?> ShowAsync(IReadOnlyList<string> paths, IntPtr block)
        {
            try
            {
                var files = await Task.Run(() => paths.Select(OpenFile).ToArray());
                _session?.Close();
                _session = null;
                var session = new Session(files, paths.Count == 1 ? System.IO.Path.GetFileName(paths[0]) : $"{paths.Count} Dateien");
                try
                {
                    session.Show(block);
                }
                catch
                {
                    session.Close();
                    throw;
                }
                _session = session;
                Log.Info($"Teilen: Fenster angefordert ({paths.Count} Dateien)");
                return null;
            }
            catch (Exception ex)
            {
                Log.Error("Teilen fehlgeschlagen", ex);
                return ex.Message;
            }
        }

        private static object OpenFile(string path)
        {
            try
            {
                return LoadFile(path);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new InvalidOperationException($"Windows gibt diese Datei nicht zum Teilen frei:\n{System.IO.Path.GetFileName(path)}", ex);
            }
        }

        /// <summary>Öffnet eine Datei so, wie das Teilen-Fenster sie braucht (Hintergrund-Thread).</summary>
        private static object LoadFile(string path)
        {
            var statics = (IStorageFileStatics)Factory("Windows.Storage.StorageFile", typeof(IStorageFileStatics).GUID);
            object operation;
            using (var text = new HString(path))
                Check(statics.GetFileFromPathAsync(text.Handle, out operation));

            var info = (IAsyncInfo)operation;
            var deadline = DateTime.UtcNow + LoadTimeout;
            int status;
            while (true)
            {
                Check(info.get_Status(out status));
                if (status != 0) // 0 = läuft noch
                    break;
                if (DateTime.UtcNow > deadline)
                {
                    info.Cancel();
                    throw new TimeoutException($"Die Datei antwortet nicht: {path}");
                }
                Thread.Sleep(10);
            }
            if (status != 1) // 1 = fertig
            {
                Check(info.get_ErrorCode(out int error));
                Check(error);
                throw new InvalidOperationException($"Die Datei konnte nicht geöffnet werden: {path}");
            }
            Check(((IAsyncOperationOfStorageFile)operation).GetResults(out var file));
            return file;
        }

        private static object Factory(string className, Guid iid)
        {
            using var name = new HString(className);
            Check(RoGetActivationFactory(name.Handle, ref iid, out var factory));
            return factory;
        }

        private static void Check(int hr) => Marshal.ThrowExceptionForHR(hr, new IntPtr(-1));

        /// <summary>
        /// Ein Teilen-Vorgang. Das Teilen-Fenster braucht ein gewöhnliches Programmfenster als Besitzer; die Blöcke
        /// gehören zum Desktop. Deshalb liegt so lange ein unsichtbares Fenster an der Stelle des Blocks.
        /// </summary>
        private sealed class Session : IDataRequestedHandler
        {
            private readonly object[] _files;
            private readonly string _title;
            private readonly Window _window;
            private readonly DispatcherTimer _closeTimer;
            private IDataTransferManager? _manager;
            private bool _shown, _closed;

            public Session(object[] files, string title)
            {
                _files = files;
                _title = title;
                _window = new Window
                {
                    Title = "Blockx",
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true,
                    Background = Brushes.Transparent,
                    ShowInTaskbar = false
                };
                _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
                _closeTimer.Tick += (_, _) => Close();
                _window.Deactivated += (_, _) => _shown = true;
                _window.Activated += (_, _) =>
                {
                    // Teilen-Fenster wieder zu: noch kurz warten, falls die Übertragung gerade läuft
                    if (!_shown || _closed)
                        return;
                    _closeTimer.Stop();
                    _closeTimer.Interval = TimeSpan.FromSeconds(30);
                    _closeTimer.Start();
                };
            }

            public void Show(IntPtr block)
            {
                IntPtr hwnd = new WindowInteropHelper(_window).EnsureHandle();
                if (NativeMethods.GetWindowRect(block, out var r))
                    NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top,
                        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
                _window.Show();
                _window.Activate();
                _closeTimer.Start();

                var interop = (IDataTransferManagerInterop)Factory("Windows.ApplicationModel.DataTransfer.DataTransferManager",
                    typeof(IDataTransferManagerInterop).GUID);
                var iid = typeof(IDataTransferManager).GUID;
                Check(interop.GetForWindow(hwnd, ref iid, out var manager));
                _manager = (IDataTransferManager)manager;
                Check(_manager.add_DataRequested(this, out _));
                Check(interop.ShowShareUIForWindow(hwnd));
            }

            /// <summary>Windows fragt, was geteilt werden soll.</summary>
            public int Invoke(IntPtr sender, IntPtr args)
            {
                try
                {
                    var requested = (IDataRequestedEventArgs)Marshal.GetObjectForIUnknown(args);
                    Check(requested.get_Request(out var request));
                    Check(request.get_Data(out var data));
                    Check(data.get_Properties(out var properties));
                    using (var title = new HString(_title))
                        Check(properties.put_Title(title.Handle));
                    Check(data.SetStorageItemsReadOnly(new FileList(_files)));
                    return 0;
                }
                catch (Exception ex)
                {
                    Log.Error("Teilen: Dateien konnten nicht übergeben werden", ex);
                    return ex.HResult;
                }
            }

            public void Close()
            {
                if (_closed)
                    return;
                _closed = true;
                _closeTimer.Stop();
                _window.Close();
            }
        }

        /// <summary>Die Dateien als Windows-Auflistung.</summary>
        private sealed class FileList : IInspectable, IIterableOfStorageItem
        {
            private readonly object[] _files;

            public FileList(object[] files) => _files = files;

            public int First(out IIteratorOfStorageItem iterator)
            {
                iterator = new FileIterator(_files);
                return 0;
            }

            public int GetIids(out int count, out IntPtr iids) => NoIids(out count, out iids);
            public int GetRuntimeClassName(out IntPtr name) => NoName(out name);
            public int GetTrustLevel(out int level) => BaseTrust(out level);
        }

        private sealed class FileIterator : IInspectable, IIteratorOfStorageItem
        {
            private const int E_BOUNDS = unchecked((int)0x8000000B);
            private readonly object[] _files;
            private int _index;

            public FileIterator(object[] files) => _files = files;

            public int get_Current(out IntPtr item)
            {
                item = IntPtr.Zero;
                if (_index >= _files.Length)
                    return E_BOUNDS;
                item = Marshal.GetComInterfaceForObject(_files[_index], typeof(IStorageItem));
                return 0;
            }

            public int get_HasCurrent(out byte value)
            {
                value = _index < _files.Length ? (byte)1 : (byte)0;
                return 0;
            }

            public int MoveNext(out byte value)
            {
                if (_index < _files.Length)
                    _index++;
                return get_HasCurrent(out value);
            }

            public int GetMany(uint capacity, IntPtr items, out uint actual)
            {
                actual = 0;
                while (actual < capacity && _index < _files.Length)
                {
                    get_Current(out var item);
                    Marshal.WriteIntPtr(items, (int)actual * IntPtr.Size, item);
                    actual++;
                    _index++;
                }
                return 0;
            }

            public int GetIids(out int count, out IntPtr iids) => NoIids(out count, out iids);
            public int GetRuntimeClassName(out IntPtr name) => NoName(out name);
            public int GetTrustLevel(out int level) => BaseTrust(out level);
        }

        private static int NoIids(out int count, out IntPtr iids)
        {
            count = 0;
            iids = IntPtr.Zero;
            return 0;
        }

        private static int NoName(out IntPtr name)
        {
            name = IntPtr.Zero; // leere Zeichenfolge
            return 0;
        }

        private static int BaseTrust(out int level)
        {
            level = 0;
            return 0;
        }

        /// <summary>Zeichenfolge für Windows-Runtime-Aufrufe.</summary>
        private sealed class HString : IDisposable
        {
            public IntPtr Handle { get; }

            public HString(string text)
            {
                Check(WindowsCreateString(text, text.Length, out var handle));
                Handle = handle;
            }

            public void Dispose() => WindowsDeleteString(Handle);
        }

        // =====================================================================
        //  Windows-Schnittstellen. .NET kennt kein „InterfaceIsIInspectable“ mehr, deshalb stehen die drei
        //  Methoden von IInspectable jeweils vorne. Nur die benötigten Methoden, die Plätze davor als Platzhalter.
        // =====================================================================

        [ComImport, Guid("af86e2e0-b12d-4c6a-9c5a-d7aa65101e90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IInspectable
        {
            [PreserveSig] int GetIids(out int count, out IntPtr iids);
            [PreserveSig] int GetRuntimeClassName(out IntPtr name);
            [PreserveSig] int GetTrustLevel(out int level);
        }

        [ComImport, Guid("3a3dcd6c-3eab-43dc-bcde-45671ce800c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataTransferManagerInterop
        {
            [PreserveSig] int GetForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object manager);
            [PreserveSig] int ShowShareUIForWindow(IntPtr hwnd);
        }

        [ComImport, Guid("a5caee9b-8708-49d1-8d36-67d25a8da00c"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataTransferManager
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            [PreserveSig] int add_DataRequested([MarshalAs(UnmanagedType.Interface)] IDataRequestedHandler handler, out long token);
        }

        [ComImport, Guid("ec6f9cc8-46d0-5e0e-b4d2-7d7773ae37a0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataRequestedHandler
        {
            [PreserveSig] int Invoke(IntPtr sender, IntPtr args);
        }

        [ComImport, Guid("cb8ba807-6ac5-43c9-8ac5-9ba232163182"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataRequestedEventArgs
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            [PreserveSig] int get_Request([MarshalAs(UnmanagedType.Interface)] out IDataRequest request);
        }

        [ComImport, Guid("4341ae3b-fc12-4e53-8c02-ac714c415a27"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataRequest
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            [PreserveSig] int get_Data([MarshalAs(UnmanagedType.Interface)] out IDataPackage data);
        }

        [ComImport, Guid("61ebf5c7-efea-4346-9554-981d7e198ffe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataPackage
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            void GetView();
            [PreserveSig] int get_Properties([MarshalAs(UnmanagedType.Interface)] out IDataPackagePropertySet properties);
            void get_RequestedOperation(); void put_RequestedOperation();
            void add_OperationCompleted(); void remove_OperationCompleted();
            void add_Destroyed(); void remove_Destroyed();
            void SetData(); void SetDataProvider(); void SetText(); void SetUri(); void SetHtmlFormat();
            void get_ResourceMap(); void SetRtf(); void SetBitmap();
            [PreserveSig] int SetStorageItemsReadOnly([MarshalAs(UnmanagedType.Interface)] IIterableOfStorageItem items);
        }

        [ComImport, Guid("cd1c93eb-4c4c-443a-a8d3-f5c241e91689"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDataPackagePropertySet
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            void get_Title();
            [PreserveSig] int put_Title(IntPtr title);
        }

        [ComImport, Guid("5984c710-daf2-43c8-8bb4-a4d3eacfd03f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IStorageFileStatics
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            [PreserveSig] int GetFileFromPathAsync(IntPtr path, [MarshalAs(UnmanagedType.IUnknown)] out object operation);
        }

        [ComImport, Guid("4207a996-ca2f-42f7-bde8-8b10457a7f30"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IStorageItem
        {
        }

        [ComImport, Guid("00000036-0000-0000-c000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAsyncInfo
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            void get_Id();
            [PreserveSig] int get_Status(out int status);
            [PreserveSig] int get_ErrorCode(out int error);
            [PreserveSig] int Cancel();
        }

        [ComImport, Guid("5e52f8ce-aced-5a42-95b4-f674dd84885e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAsyncOperationOfStorageFile
        {
            void Inspectable1(); void Inspectable2(); void Inspectable3();
            void put_Completed(); void get_Completed();
            [PreserveSig] int GetResults([MarshalAs(UnmanagedType.IUnknown)] out object file);
        }

        [ComImport, Guid("bb8b8418-65d1-544b-b083-6d172f568c73"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IIterableOfStorageItem
        {
            [PreserveSig] int GetIids(out int count, out IntPtr iids);
            [PreserveSig] int GetRuntimeClassName(out IntPtr name);
            [PreserveSig] int GetTrustLevel(out int level);
            [PreserveSig] int First([MarshalAs(UnmanagedType.Interface)] out IIteratorOfStorageItem iterator);
        }

        [ComImport, Guid("05b487c2-3830-5d3c-98da-25fa11542dbd"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IIteratorOfStorageItem
        {
            [PreserveSig] int GetIids(out int count, out IntPtr iids);
            [PreserveSig] int GetRuntimeClassName(out IntPtr name);
            [PreserveSig] int GetTrustLevel(out int level);
            [PreserveSig] int get_Current(out IntPtr item);
            [PreserveSig] int get_HasCurrent(out byte value);
            [PreserveSig] int MoveNext(out byte value);
            [PreserveSig] int GetMany(uint capacity, IntPtr items, out uint actual);
        }

        [DllImport("combase.dll")]
        private static extern int RoGetActivationFactory(IntPtr className, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object factory);

        [DllImport("combase.dll", CharSet = CharSet.Unicode)]
        private static extern int WindowsCreateString(string text, int length, out IntPtr handle);

        [DllImport("combase.dll")]
        private static extern int WindowsDeleteString(IntPtr handle);
    }
}
