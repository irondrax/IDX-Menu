// IdxMenu.TaskbarTap
//
// Since Windows 11 22H2 the taskbar draws its background with XAML (Taskbar.TaskbarBackground, which
// contains the rectangles "BackgroundFill" and "BackgroundStroke"). That background covers any accent
// effect applied to Shell_TrayWnd, so IDX-Menu loads this DLL into explorer.exe through the documented
// XAML diagnostics entry point InitializeXamlDiagnosticsEx. The DLL watches the visual tree and, on request,
// makes those two rectangles transparent. While the IDX bar replaces the taskbar it also acts as a crash
// guard: if IDX-Menu ends without restoring the hidden Windows taskbar, the DLL shows it again. Everything else (blur, acrylic, colors) is still done by
// IDX-Menu itself with SetWindowCompositionAttribute.
//
// Control protocol (posted by IDX-Menu to the message-only window of class kWindowClass):
//   WM_TAP_APPLY  wParam = TapFlags   – 0 restores the original Windows look
//                 lParam = app bar state (ABS_*) to restore when TapHideTaskbar is cleared
//   WM_TAP_OWNER  wParam = process id – restore automatically when that process exits

#include <windows.h>
#include <shellapi.h>
#include <unknwn.h>
#include <objbase.h>
#include <ocidl.h>
#include <xamlOM.h>

// winbase.h defines GetCurrentTime as a macro, which clashes with a C++/WinRT member of the same name.
#undef GetCurrentTime

#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.UI.h>
#include <winrt/Windows.UI.Core.h>
#include <winrt/Windows.UI.Xaml.h>
#include <winrt/Windows.UI.Xaml.Media.h>
#include <winrt/Windows.UI.Xaml.Shapes.h>

#include <cwchar>
#include <string_view>
#include <thread>
#include <unordered_map>
#include <unordered_set>
#include <vector>

namespace wf = winrt::Windows::Foundation;
namespace wux = winrt::Windows::UI::Xaml;

namespace
{
    // {E3B2A7C4-6F1D-4C8B-9A35-2D7F0B6C1E94} – must match ExplorerTap.cs
    constexpr GUID CLSID_TaskbarTap = { 0xe3b2a7c4, 0x6f1d, 0x4c8b, { 0x9a, 0x35, 0x2d, 0x7f, 0x0b, 0x6c, 0x1e, 0x94 } };

    constexpr wchar_t kWindowClass[] = L"IdxMenu.TaskbarTap.1";
    constexpr UINT WM_TAP_APPLY = WM_APP + 1;
    constexpr UINT WM_TAP_OWNER = WM_APP + 2;

    enum TapFlags : WPARAM
    {
        TapClearFill = 1,
        TapHideStroke = 2,
        // IDX-Menu hid the Explorer taskbar (IDX bar): show it again when the flag is cleared or IDX-Menu exits.
        TapHideTaskbar = 4,
    };

    HMODULE g_module = nullptr;

    std::wstring_view View(BSTR text) noexcept
    {
        return text ? std::wstring_view(text, SysStringLen(text)) : std::wstring_view();
    }

    struct Target
    {
        winrt::weak_ref<wux::Shapes::Shape> Shape;
        bool IsStroke = false;
        bool Applied = false;
        bool HadLocalValue = false;
        wf::IInspectable Original{ nullptr };
    };

    struct Tap : winrt::implements<Tap, IObjectWithSite, IVisualTreeServiceCallback2>
    {
        // ---------------------------------------------------------------- IObjectWithSite
        HRESULT STDMETHODCALLTYPE SetSite(IUnknown* site) noexcept override
        {
            try
            {
                m_diagnostics = nullptr;
                m_site = nullptr;
                if (!site) return S_OK;

                m_site.copy_from(site);
                m_diagnostics = m_site.try_as<IXamlDiagnostics>();
                if (!m_diagnostics) return E_NOINTERFACE;

                BSTR data = nullptr;
                if (SUCCEEDED(m_diagnostics->GetInitializationData(&data)) && data)
                {
                    m_pendingOwner = static_cast<DWORD>(std::wcstoul(data, nullptr, 10));
                    SysFreeString(data);
                }

                // The object lives as long as Explorer: the DLL is never unloaded.
                m_self = get_strong();

                // AdviseVisualTreeChange blocks until the current tree has been reported on the UI thread,
                // so it must not be called from the UI thread itself.
                auto self = get_strong();
                std::thread([self]
                {
                    if (auto service = self->m_site.try_as<IVisualTreeService>())
                        service->AdviseVisualTreeChange(self.get());
                }).detach();
                return S_OK;
            }
            catch (...)
            {
                return winrt::to_hresult();
            }
        }

        HRESULT STDMETHODCALLTYPE GetSite(REFIID riid, void** result) noexcept override
        {
            if (!result) return E_POINTER;
            *result = nullptr;
            return m_site ? m_site->QueryInterface(riid, result) : E_FAIL;
        }

        // ---------------------------------------------------------------- IVisualTreeServiceCallback(2)
        HRESULT STDMETHODCALLTYPE OnVisualTreeChange(ParentChildRelation relation, VisualElement element,
                                                     VisualMutationType mutationType) noexcept override
        {
            try
            {
                EnsureWindow();
                if (mutationType == Add)
                {
                    const auto type = View(element.Type);
                    if (type == L"Taskbar.TaskbarBackground")
                    {
                        m_background.insert(element.Handle);
                    }
                    else if (m_background.contains(relation.Parent))
                    {
                        m_background.insert(element.Handle);
                        const auto name = View(element.Name);
                        if (type == L"Windows.UI.Xaml.Shapes.Rectangle" && (name == L"BackgroundFill" || name == L"BackgroundStroke"))
                            Track(element.Handle, name == L"BackgroundStroke");
                    }
                }
                else if (mutationType == Remove)
                {
                    m_background.erase(element.Handle);
                    m_targets.erase(element.Handle);
                }
            }
            catch (...)
            {
                // Never let an exception escape into Explorer.
            }
            return S_OK;
        }

        HRESULT STDMETHODCALLTYPE OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) noexcept override
        {
            return S_OK;
        }

    private:
        winrt::com_ptr<IUnknown> m_site;
        winrt::com_ptr<IXamlDiagnostics> m_diagnostics;
        winrt::com_ptr<Tap> m_self;
        HWND m_window = nullptr;
        WPARAM m_flags = 0;
        LPARAM m_restoreState = ABS_ALWAYSONTOP;
        DWORD m_pendingOwner = 0;
        HANDLE m_ownerProcess = nullptr;
        HANDLE m_ownerWait = nullptr;
        std::unordered_set<InstanceHandle> m_background;
        std::unordered_map<InstanceHandle, Target> m_targets;

        void Track(InstanceHandle handle, bool isStroke)
        {
            winrt::com_ptr<::IInspectable> raw;
            if (FAILED(m_diagnostics->GetIInspectableFromHandle(handle, raw.put()))) return;
            auto shape = raw.try_as<wux::Shapes::Shape>();
            if (!shape) return;

            Target target;
            target.Shape = winrt::make_weak(shape);
            target.IsStroke = isStroke;
            auto [it, _] = m_targets.insert_or_assign(handle, std::move(target));
            Update(it->second);
        }

        void Update(Target& target)
        {
            auto shape = target.Shape.get();
            if (!shape) return;
            if (auto dispatcher = shape.Dispatcher(); dispatcher && !dispatcher.HasThreadAccess()) return;

            const bool hide = (m_flags & (target.IsStroke ? TapHideStroke : TapClearFill)) != 0;
            const auto property = wux::Shapes::Shape::FillProperty();
            if (hide && !target.Applied)
            {
                auto local = shape.ReadLocalValue(property);
                target.HadLocalValue = local != wux::DependencyProperty::UnsetValue();
                target.Original = nullptr;
                if (target.HadLocalValue) target.Original = local;
                shape.Fill(wux::Media::SolidColorBrush(winrt::Windows::UI::Colors::Transparent()));
                target.Applied = true;
            }
            else if (!hide && target.Applied)
            {
                if (target.HadLocalValue) shape.SetValue(property, target.Original);
                else shape.ClearValue(property);
                target.Original = nullptr;
                target.Applied = false;
            }
        }

        void UpdateAll()
        {
            for (auto it = m_targets.begin(); it != m_targets.end();)
            {
                if (!it->second.Shape.get())
                {
                    it = m_targets.erase(it);
                    continue;
                }
                try { Update(it->second); } catch (...) {}
                ++it;
            }
        }

        // ---------------------------------------------------------------- control window (UI thread)
        void EnsureWindow()
        {
            if (m_window) return;

            WNDCLASSEXW wc{ sizeof(wc) };
            wc.lpfnWndProc = WindowProc;
            wc.hInstance = g_module;
            wc.lpszClassName = kWindowClass;
            RegisterClassExW(&wc); // fails harmlessly if already registered

            m_window = CreateWindowExW(0, kWindowClass, L"", 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, g_module, this);
            if (m_window && m_pendingOwner) PostMessageW(m_window, WM_TAP_OWNER, m_pendingOwner, 0);
        }

        void WatchOwner(DWORD processId)
        {
            if (m_ownerWait)
            {
                UnregisterWaitEx(m_ownerWait, nullptr);
                m_ownerWait = nullptr;
            }
            if (m_ownerProcess)
            {
                CloseHandle(m_ownerProcess);
                m_ownerProcess = nullptr;
            }
            if (!processId) return;

            m_ownerProcess = OpenProcess(SYNCHRONIZE, FALSE, processId);
            if (!m_ownerProcess) return;
            RegisterWaitForSingleObject(&m_ownerWait, m_ownerProcess, [](void* context, BOOLEAN)
            {
                // IDX-Menu exited (or crashed): give Explorer its normal look back.
                PostMessageW(static_cast<HWND>(context), WM_TAP_APPLY, 0, 0);
            }, m_window, INFINITE, WT_EXECUTEONLYONCE);
        }

        // Shows Explorer's own taskbars again (the IDX bar's tray window in IDX-Menu has the same class name).
        void RestoreTaskbars() noexcept
        {
            // Showing a taskbar changes the window order FindWindowEx walks along: with two or more secondary
            // taskbars it never came to an end. So first find them all, then show them.
            for (const HWND h : OwnWindows(L"Shell_TrayWnd"))
            {
                APPBARDATA abd{ sizeof(abd) };
                abd.hWnd = h;
                abd.lParam = m_restoreState;
                SHAppBarMessage(ABM_SETSTATE, &abd);
                ShowWindow(h, SW_SHOWNA);
            }
            for (const HWND h : OwnWindows(L"Shell_SecondaryTrayWnd")) ShowWindow(h, SW_SHOWNA);
        }

        // Top level windows of this process with the class.
        static std::vector<HWND> OwnWindows(const wchar_t* className) noexcept
        {
            struct Search { const wchar_t* Class; std::vector<HWND> Found; } search{ className, {} };
            EnumWindows([](HWND h, LPARAM context) noexcept -> BOOL
            {
                auto& s = *reinterpret_cast<Search*>(context);
                DWORD pid = 0;
                GetWindowThreadProcessId(h, &pid);
                wchar_t name[64]{};
                if (pid == GetCurrentProcessId() && GetClassNameW(h, name, 64) && wcscmp(name, s.Class) == 0) s.Found.push_back(h);
                return TRUE;
            }, reinterpret_cast<LPARAM>(&search));
            return std::move(search.Found);
        }

        static LRESULT CALLBACK WindowProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam) noexcept
        {
            if (message == WM_NCCREATE)
            {
                auto create = reinterpret_cast<CREATESTRUCTW*>(lParam);
                SetWindowLongPtrW(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(create->lpCreateParams));
            }

            auto self = reinterpret_cast<Tap*>(GetWindowLongPtrW(hwnd, GWLP_USERDATA));
            if (self)
            {
                switch (message)
                {
                case WM_TAP_APPLY:
                {
                    const WPARAM previous = self->m_flags;
                    self->m_flags = wParam & (TapClearFill | TapHideStroke | TapHideTaskbar);
                    if (self->m_flags & TapHideTaskbar) self->m_restoreState = lParam & (ABS_AUTOHIDE | ABS_ALWAYSONTOP);
                    else if (previous & TapHideTaskbar) self->RestoreTaskbars();
                    self->UpdateAll();
                    return 0;
                }
                case WM_TAP_OWNER:
                    self->WatchOwner(static_cast<DWORD>(wParam));
                    return 0;
                default:
                    break;
                }
            }
            return DefWindowProcW(hwnd, message, wParam, lParam);
        }
    };

    struct Factory : winrt::implements<Factory, IClassFactory>
    {
        HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID riid, void** result) noexcept override
        {
            if (!result) return E_POINTER;
            *result = nullptr;
            if (outer) return CLASS_E_NOAGGREGATION;
            try
            {
                return winrt::make_self<Tap>()->QueryInterface(riid, result);
            }
            catch (...)
            {
                return winrt::to_hresult();
            }
        }

        HRESULT STDMETHODCALLTYPE LockServer(BOOL) noexcept override
        {
            return S_OK;
        }
    };
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = module;
        DisableThreadLibraryCalls(module);
    }
    return TRUE;
}

_Use_decl_annotations_
STDAPI DllGetClassObject(REFCLSID clsid, REFIID riid, LPVOID* result)
{
    if (!result) return E_POINTER;
    *result = nullptr;
    if (clsid != CLSID_TaskbarTap) return CLASS_E_CLASSNOTAVAILABLE;
    try
    {
        return winrt::make_self<Factory>()->QueryInterface(riid, result);
    }
    catch (...)
    {
        return winrt::to_hresult();
    }
}

_Use_decl_annotations_
STDAPI DllCanUnloadNow()
{
    // Explorer keeps the visual tree callback; unloading would leave a dangling pointer.
    return S_FALSE;
}
