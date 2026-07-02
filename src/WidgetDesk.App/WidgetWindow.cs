using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace WidgetDesk.App;

public sealed class WidgetWindow : Window
{
    private const int GwlExStyle = -20;
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private readonly Border _editOverlay = new();
    private readonly Grid _root = new();
    private WidgetInstance _instance;
    private readonly Action<string, Rect> _boundsChanged;
    private IWidgetRenderer? _renderer;
    private bool _isEditMode;

    public WidgetWindow(WidgetInstance instance, Action<string, Rect> boundsChanged)
    {
        _instance = instance;
        _boundsChanged = boundsChanged;

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Manual;
        Left = instance.Bounds.X;
        Top = instance.Bounds.Y;
        Width = instance.Bounds.Width;
        Height = instance.Bounds.Height;
        Title = $"WidgetDesk - {instance.InstanceId}";

        _editOverlay.BorderThickness = new Thickness(2);
        _editOverlay.BorderBrush = Brushes.Transparent;
        _editOverlay.CornerRadius = new CornerRadius(24);
        _editOverlay.IsHitTestVisible = false;

        Content = _root;
        _root.Children.Add(_editOverlay);

        MouseLeftButtonDown += OnMouseLeftButtonDown;
        LocationChanged += (_, _) => SaveBounds();
        SizeChanged += (_, _) => SaveBounds();
        SourceInitialized += (_, _) =>
        {
            HideFromAltTab();
            ApplyClickThrough();
        };
    }

    public async Task MountRendererAsync(IWidgetRenderer renderer)
    {
        if (_renderer is not null)
        {
            await _renderer.DisposeAsync();
        }

        _renderer = renderer;
        _root.Children.Clear();
        _root.Children.Add(renderer.View);
        _root.Children.Add(_editOverlay);
        if (renderer is WebView2WidgetRenderer)
        {
            _ = renderer.InitializeAsync();
        }
        else
        {
            await renderer.InitializeAsync();
        }
    }

    public void SetEditMode(bool isEditMode)
    {
        _isEditMode = isEditMode;
        _editOverlay.BorderBrush = isEditMode ? (Brush)new BrushConverter().ConvertFromString("#FF7AA2FF")! : Brushes.Transparent;
        Cursor = isEditMode ? Cursors.SizeAll : Cursors.Arrow;
        ApplyClickThrough();

        if (_renderer is not null)
        {
            _ = _renderer.OnEditModeChangedAsync(isEditMode);
        }
    }

    public async Task ApplyThemeAsync(ResolvedTheme theme)
    {
        if (_renderer is not null)
        {
            await _renderer.ApplyThemeAsync(theme);
        }
    }

    public async Task UpdateSettingsAsync(JsonObject settings)
    {
        _instance.Settings = settings;
        if (_renderer is not null)
        {
            await _renderer.UpdateSettingsAsync(settings);
        }
    }

    public void UpdateInstance(WidgetInstance instance)
    {
        _instance = instance;
        ApplyClickThrough();
    }

    public void ApplyBounds(Rect bounds)
    {
        Left = bounds.X;
        Top = bounds.Y;
        Width = bounds.Width;
        Height = bounds.Height;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_isEditMode || _instance.Locked)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch
        {
            // DragMove can throw when capture is lost during fast mode switches.
        }
    }

    private void SaveBounds()
    {
        if (IsLoaded)
        {
            _boundsChanged(_instance.InstanceId, new Rect(Left, Top, Width, Height));
        }
    }

    private void ApplyClickThrough()
    {
        var helper = new WindowInteropHelper(this);
        if (helper.Handle == IntPtr.Zero)
        {
            return;
        }

        var style = GetWindowLong(helper.Handle, GwlExStyle);
        var shouldClickThrough = !_isEditMode && _instance.InteractionMode == WidgetInteractionMode.Passive;
        style = shouldClickThrough ? style | WsExTransparent : style & ~WsExTransparent;
        SetWindowLong(helper.Handle, GwlExStyle, style | WsExToolWindow | WsExNoActivate);
    }

    private void HideFromAltTab()
    {
        var helper = new WindowInteropHelper(this);
        if (helper.Handle == IntPtr.Zero)
        {
            return;
        }

        var style = GetWindowLong(helper.Handle, GwlExStyle);
        SetWindowLong(helper.Handle, GwlExStyle, style | WsExToolWindow | WsExNoActivate);
    }

    protected override async void OnClosed(EventArgs e)
    {
        if (_renderer is not null)
        {
            await _renderer.DisposeAsync();
        }

        base.OnClosed(e);
    }

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
}
