using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Clipboard = System.Windows.Clipboard;
using Color = System.Windows.Media.Color;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;
using TextBox = System.Windows.Controls.TextBox;

namespace GlassSuite
{
    /// <summary>
    /// Flagship Daily-Driver Optical-Glass File Explorer.
    /// Grid/List view toggle, Sort (Name/Date/Size), Instant Glass Preview Pane (images & code/text),
    /// Inline Rename (F2), Cut/Copy/Recursive Folder Paste, Safe Recycle-Bin Delete, Multi-Drive cards, Free Resize Grip.
    /// </summary>
    public class GlassExplorerWindow : Window
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEOPSTRUCT
        {
            public IntPtr hwnd;
            public uint wFunc;
            public string pFrom;
            public string pTo;
            public ushort fFlags;
            public bool fAnyOperationsAborted;
            public IntPtr hNameMappings;
            public string lpszProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref SHFILEOPSTRUCT FileOp);

        private const uint FO_DELETE = 3;
        private const ushort FOF_ALLOWUNDO = 0x0040;
        private const ushort FOF_NOCONFIRMATION = 0x0010;

        private readonly OpticalBackdrop.OpticalGlassCard _glassCard;
        private readonly TextBlock _tabTitle, _folderHeading, _statusCount, _statusRight;
        private readonly TextBlock _viewBtnTxt, _sortBtnTxt;
        private readonly TextBox _pathBox, _searchBox, _renameBox;
        private readonly Border _renameBar, _previewPane;
        private readonly ColumnDefinition _previewCol;
        private readonly StackPanel _previewHost;
        private readonly WrapPanel _fileGrid, _drivesWrap;
        private readonly StackPanel _fileList;
        private readonly Dictionary<string, (Border item, Border bar, string path)> _navItems = new Dictionary<string, (Border, Border, string)>();
        private readonly Stack<string> _history = new Stack<string>();
        private ThemeConfig _cfg;
        private string _currentPath;
        private string _selectedPath;
        private string _cutSourcePath;
        private Border _selectedCard;
        private bool _isMax;
        private bool _listView = false;
        private bool _showPreview = true;
        private bool _showHiddenFiles = false;
        private int _sortMode = 0; // 0=Name, 1=Date, 2=Size
        private Rect _restoreRect;

        public event Action VisibilityToggled;

        public GlassExplorerWindow(ThemeConfig cfg)
        {
            _cfg = cfg;
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            Title = "Glass File Explorer";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            GlassUI.ApplyRazorSharpRendering(this);
            Width = 900 + pad * 2;
            Height = 540 + pad * 2;
            Left = 260 - pad;
            Top = 52 - pad;

            _glassCard = new OpticalBackdrop.OpticalGlassCard(cornerRadius: cfg.CornerRadius, hasOuterShadow: true);
            var outerGrid = new Grid();
            var root = new DockPanel();

            // ---- TITLEBAR ----
            var titlebar = new DockPanel { Height = 40, Margin = new Thickness(12, 0, 10, 0), Background = Brushes.Transparent };
            titlebar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.Handled) return;
                if (e.ClickCount == 2) ToggleMaximize();
                else if (!_isMax && e.ButtonState == MouseButtonState.Pressed)
                    try { DragMove(); } catch { }
            };

            var ctrls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            ctrls.Children.Add(MakeWinCtrl("–", () => { Hide(); VisibilityToggled?.Invoke(); }, false));
            ctrls.Children.Add(MakeWinCtrl("□", ToggleMaximize, false));
            ctrls.Children.Add(MakeWinCtrl("✕", () => { Hide(); VisibilityToggled?.Invoke(); }, true));
            DockPanel.SetDock(ctrls, Dock.Right);

            var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var activeTabContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var fIc = GlassUI.IconFolder();
            if (fIc is FrameworkElement fe) fe.Margin = new Thickness(0, 0, 7, 0);
            _tabTitle = GlassUI.MakeText("Home", 12, "TextPrimary", FontWeights.Medium);
            _tabTitle.VerticalAlignment = VerticalAlignment.Center;
            activeTabContent.Children.Add(fIc);
            activeTabContent.Children.Add(_tabTitle);
            var tab1 = new Border { Height = 28, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 0, 12, 0), Child = activeTabContent };
            tab1.SetResourceReference(Border.BackgroundProperty, "ActiveBg");

            var tab2 = MakeTabChip("Projects", () => NavigateTo("Projects", ConfigStore.BaseDir));
            var tab3 = MakeTabChip("Downloads", () => NavigateTo("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")));

            tabs.Children.Add(tab1);
            tabs.Children.Add(tab2);
            tabs.Children.Add(tab3);
            titlebar.Children.Add(ctrls);
            titlebar.Children.Add(tabs);
            DockPanel.SetDock(titlebar, Dock.Top);
            root.Children.Add(titlebar);
            AddDockedDiv(root, Dock.Top);

            // ---- TOOLBAR ----
            var toolbar = new DockPanel { Margin = new Thickness(12, 8, 12, 8) };
            var navBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            navBtns.Children.Add(MakeToolBtn("‹", "Back (Backspace)", GoBack));
            navBtns.Children.Add(MakeToolBtn("↑", "Up one level", GoUp));
            navBtns.Children.Add(MakeToolBtn("↻", "Refresh (F5)", () => { RenderCurrentFolder(); UpdateDriveCards(); }));
            navBtns.Children.Add(MakeToolBtn("+ Folder", "Create New Folder", CreateNewFolder));

            _viewBtnTxt = GlassUI.MakeText("⊞ Grid", 11, "TextPrimary", FontWeights.Medium);
            _viewBtnTxt.VerticalAlignment = VerticalAlignment.Center;
            var viewBtn = GlassUI.MakeGlassCardButton(_viewBtnTxt, ToggleViewMode, 8, new Thickness(8, 3, 8, 3));
            viewBtn.Margin = new Thickness(0, 0, 5, 0); viewBtn.Height = 30; viewBtn.ToolTip = "Toggle Grid / List View";
            viewBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            navBtns.Children.Add(viewBtn);

            _sortBtnTxt = GlassUI.MakeText("↕ Name", 11, "TextPrimary", FontWeights.Medium);
            _sortBtnTxt.VerticalAlignment = VerticalAlignment.Center;
            var sortBtn = GlassUI.MakeGlassCardButton(_sortBtnTxt, CycleSort, 8, new Thickness(8, 3, 8, 3));
            sortBtn.Margin = new Thickness(0, 0, 5, 0); sortBtn.Height = 30; sortBtn.ToolTip = "Sort by Name / Date / Size";
            sortBtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            navBtns.Children.Add(sortBtn);

            navBtns.Children.Add(MakeToolBtn("◧", "Toggle Preview Pane", TogglePreviewPane));
            navBtns.Children.Add(MakeToolBtn("•", "Show / Hide Dotfiles & Hidden Items", () => { _showHiddenFiles = !_showHiddenFiles; RenderCurrentFolder(); _statusRight.Text = _showHiddenFiles ? "Hidden files: ON" : "Hidden files: OFF"; }));
            DockPanel.SetDock(navBtns, Dock.Left);

            _searchBox = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Filter folder items..." };
            _searchBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _searchBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _searchBox.TextChanged += (s, e) => RenderCurrentFolder();
            var searchBorder = new Border { Width = 148, Height = 30, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(8, 0, 0, 0), Child = _searchBox };
            searchBorder.SetResourceReference(Border.BackgroundProperty, "InputBg");
            searchBorder.SetResourceReference(Border.BorderBrushProperty, "Divider");
            DockPanel.SetDock(searchBorder, Dock.Right);

            _pathBox = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center };
            _pathBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _pathBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _pathBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    string typed = (_pathBox.Text ?? "").Trim();
                    if (Directory.Exists(typed))
                        NavigateTo(Path.GetFileName(typed) is string n && n.Length > 0 ? n : typed, typed);
                    else if (File.Exists(typed))
                        LaunchPath(typed);
                }
            };
            var addressBorder = new Border { Height = 30, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(4, 0, 0, 0), Child = _pathBox };
            addressBorder.SetResourceReference(Border.BackgroundProperty, "InputBg");
            addressBorder.SetResourceReference(Border.BorderBrushProperty, "Divider");

            toolbar.Children.Add(navBtns);
            toolbar.Children.Add(searchBorder);
            toolbar.Children.Add(addressBorder);
            DockPanel.SetDock(toolbar, Dock.Top);
            root.Children.Add(toolbar);
            AddDockedDiv(root, Dock.Top);

            // ---- STATUS BAR ----
            var statusBar = new DockPanel { Height = 28, Margin = new Thickness(14, 0, 26, 0) };
            _statusCount = GlassUI.MakeText("0 items", 11, "TextMuted"); _statusCount.VerticalAlignment = VerticalAlignment.Center;
            _statusRight = GlassUI.MakeText("F2 Rename · Ctrl+X/C/V · Del Recycle Bin", 10.5, "TextMuted"); _statusRight.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_statusRight, Dock.Right);
            statusBar.Children.Add(_statusRight);
            statusBar.Children.Add(_statusCount);
            DockPanel.SetDock(statusBar, Dock.Bottom);
            root.Children.Add(statusBar);
            AddDockedDiv(root, Dock.Bottom);

            // ---- MAIN BODY (Sidebar | Files | Instant Glass Preview Pane) ----
            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _previewCol = new ColumnDefinition { Width = new GridLength(224) };
            body.ColumnDefinitions.Add(_previewCol);

            var sideStack = new StackPanel { Margin = new Thickness(10, 12, 10, 10) };
            var qaLbl = GlassUI.MakeText("QUICK ACCESS", 9.5, "TextMuted", FontWeights.SemiBold); qaLbl.Margin = new Thickness(8, 0, 0, 6);
            sideStack.Children.Add(qaLbl);

            string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddNavItem(sideStack, "Home", "⌂", userHome);
            AddNavItem(sideStack, "Desktop", "◫", Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
            AddNavItem(sideStack, "Downloads", "↓", Path.Combine(userHome, "Downloads"));
            AddNavItem(sideStack, "Documents", "📄", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            AddNavItem(sideStack, "Pictures", "🖼", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            AddNavItem(sideStack, "Projects", "✦", ConfigStore.BaseDir);
            AddNavItem(sideStack, "Local Disk (C:)", "◉", @"C:\");

            var sidebarBg = new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = sideStack };
            sidebarBg.SetResourceReference(Border.BackgroundProperty, "SidebarBg");
            sidebarBg.SetResourceReference(Border.BorderBrushProperty, "Divider");
            Grid.SetColumn(sidebarBg, 0);
            body.Children.Add(sidebarBg);

            // Center Files ScrollArea
            var contentScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16, 12, 14, 14) };
            GlassUI.ApplySleekScrollbar(contentScroll);
            var contentStack = new StackPanel();

            // Inline Rename Bar (hidden until F2 or Right-Click Rename)
            var renRow = new DockPanel();
            var renOk = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Save", 10.5, "TextPrimary", FontWeights.SemiBold), CommitInlineRename, 7, new Thickness(10, 3, 10, 3), accentHighlight: true);
            var renCancel = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Cancel", 10.5, "TextSecondary"), () => _renameBar.Visibility = Visibility.Collapsed, 7, new Thickness(8, 3, 8, 3));
            renCancel.Margin = new Thickness(5, 0, 0, 0);
            DockPanel.SetDock(renCancel, Dock.Right);
            DockPanel.SetDock(renOk, Dock.Right);
            var renLbl = GlassUI.MakeText("Rename: ", 11, "TextSecondary", FontWeights.SemiBold);
            renLbl.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(renLbl, Dock.Left);
            _renameBox = new TextBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 12, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
            _renameBox.SetResourceReference(TextBox.ForegroundProperty, "TextPrimary");
            _renameBox.SetResourceReference(TextBox.CaretBrushProperty, "AccentBrush");
            _renameBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { CommitInlineRename(); e.Handled = true; }
                else if (e.Key == Key.Escape) { _renameBar.Visibility = Visibility.Collapsed; e.Handled = true; }
            };
            renRow.Children.Add(renCancel);
            renRow.Children.Add(renOk);
            renRow.Children.Add(renLbl);
            renRow.Children.Add(_renameBox);
            _renameBar = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 5, 8, 5), Margin = new Thickness(0, 0, 0, 10),
                BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed, Child = renRow
            };
            _renameBar.SetResourceReference(Border.BackgroundProperty, "InputBg");
            _renameBar.SetResourceReference(Border.BorderBrushProperty, "AccentBorder");
            contentStack.Children.Add(_renameBar);

            var secHead = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _folderHeading = GlassUI.MakeText("Home", 12, "TextSecondary", FontWeights.SemiBold);
            var pasteBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Paste", 10.5, "TextPrimary"), PasteFilesHere, 7, new Thickness(8, 2, 8, 2));
            DockPanel.SetDock(pasteBtn, Dock.Right);
            secHead.Children.Add(pasteBtn);
            secHead.Children.Add(_folderHeading);
            contentStack.Children.Add(secHead);

            _fileGrid = new WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
            _fileList = new StackPanel { Margin = new Thickness(0, 0, 0, 16), Visibility = Visibility.Collapsed };
            contentStack.Children.Add(_fileGrid);
            contentStack.Children.Add(_fileList);

            var drvHead = GlassUI.MakeText("Devices & Drives", 12, "TextSecondary", FontWeights.SemiBold); drvHead.Margin = new Thickness(0, 2, 0, 10);
            contentStack.Children.Add(drvHead);

            _drivesWrap = new WrapPanel();
            contentStack.Children.Add(_drivesWrap);

            contentScroll.Content = contentStack;
            Grid.SetColumn(contentScroll, 1);
            body.Children.Add(contentScroll);

            // Right Instant Preview Pane
            var prevScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12) };
            GlassUI.ApplySleekScrollbar(prevScroll);
            _previewHost = new StackPanel();
            prevScroll.Content = _previewHost;
            _previewPane = new Border { BorderThickness = new Thickness(1, 0, 0, 0), Child = prevScroll };
            _previewPane.SetResourceReference(Border.BackgroundProperty, "SidebarBg");
            _previewPane.SetResourceReference(Border.BorderBrushProperty, "Divider");
            Grid.SetColumn(_previewPane, 2);
            body.Children.Add(_previewPane);

            root.Children.Add(body);
            outerGrid.Children.Add(root);

            // Bottom-Right Free Resize Grip
            var grip = new Thumb
            {
                Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNWSE, Opacity = 0.45,
                ToolTip = "Tarik untuk ubah ukuran jendela"
            };
            grip.Template = CreateGripTemplate();
            grip.DragDelta += (s, e) =>
            {
                if (_isMax) return;
                Width = Math.Max(680, Width + e.HorizontalChange);
                Height = Math.Max(420, Height + e.VerticalChange);
                _glassCard.UpdateGlass(this, _cfg, tintScale: 0.90, glassOpacity: 0.94);
            };
            outerGrid.Children.Add(grip);

            _glassCard.CardContent = outerGrid;
            Content = _glassCard;

            KeyDown += HandleKeyDown;
            LocationChanged += (s, e) => _glassCard.UpdateGlass(this, _cfg, tintScale: 0.90, glassOpacity: 0.94);
            Closing += (s, e) => { e.Cancel = true; Hide(); VisibilityToggled?.Invoke(); };
            Loaded += (s, e) => { ApplyTheme(_cfg); UpdateDriveCards(); NavigateTo("Home", userHome, pushHistory: false); ShowEmptyPreview(); };
        }

        private static ControlTemplate CreateGripTemplate()
        {
            const string xaml = @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'>
                <Border Background='Transparent'><TextBlock Text='◢' FontSize='11' Foreground='#8894A3B8' HorizontalAlignment='Right' VerticalAlignment='Bottom' Margin='0,0,4,2'/></Border>
            </ControlTemplate>";
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private Border MakeTabChip(string label, Action onClick)
        {
            var t = GlassUI.MakeText(label, 12, "TextSecondary");
            t.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border { Height = 28, CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand, Child = t };
            b.MouseEnter += (s, e) => b.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        private Border MakeToolBtn(string label, string tip, Action onClick)
        {
            var txt = GlassUI.MakeText(label, label.Length > 1 ? 11 : 13.5, "TextPrimary", FontWeights.Medium);
            txt.VerticalAlignment = VerticalAlignment.Center;
            var b = GlassUI.MakeGlassCardButton(txt, onClick, 8, new Thickness(label.Length > 1 ? 8 : 9, 3, label.Length > 1 ? 8 : 9, 3));
            b.Margin = new Thickness(0, 0, 5, 0);
            b.Height = 30;
            b.ToolTip = tip;
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            return b;
        }

        private void ToggleViewMode()
        {
            _listView = !_listView;
            _viewBtnTxt.Text = _listView ? "☰ List" : "⊞ Grid";
            _fileGrid.Visibility = _listView ? Visibility.Collapsed : Visibility.Visible;
            _fileList.Visibility = _listView ? Visibility.Visible : Visibility.Collapsed;
            RenderCurrentFolder();
        }

        private void CycleSort()
        {
            _sortMode = (_sortMode + 1) % 3;
            _sortBtnTxt.Text = _sortMode == 0 ? "↕ Name" : (_sortMode == 1 ? "↕ Date" : "↕ Size");
            RenderCurrentFolder();
        }

        private void TogglePreviewPane()
        {
            _showPreview = !_showPreview;
            _previewCol.Width = _showPreview ? new GridLength(224) : new GridLength(0);
            _previewPane.Visibility = _showPreview ? Visibility.Visible : Visibility.Collapsed;
        }

        private void HandleKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control) { _pathBox.Focus(); _pathBox.SelectAll(); e.Handled = true; return; }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _searchBox.Focus(); _searchBox.SelectAll(); e.Handled = true; return; }
            if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control) { CreateNewFolder(); e.Handled = true; return; }
            if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt) { GoBack(); e.Handled = true; return; }
            if (e.Key == Key.Up && Keyboard.Modifiers == ModifierKeys.Alt) { GoUp(); e.Handled = true; return; }

            if (_searchBox.IsFocused || _pathBox.IsFocused || _renameBox.IsFocused) return;
            if (e.Key == Key.Back) { GoBack(); e.Handled = true; }
            else if (e.Key == Key.F5) { RenderCurrentFolder(); UpdateDriveCards(); e.Handled = true; }
            else if (e.Key == Key.F2 && !string.IsNullOrEmpty(_selectedPath)) { StartInlineRename(_selectedPath); e.Handled = true; }
            else if (e.Key == Key.Enter && !string.IsNullOrEmpty(_selectedPath)) { OpenPath(_selectedPath); e.Handled = true; }
            else if (e.Key == Key.Delete && !string.IsNullOrEmpty(_selectedPath)) { DeleteToRecycleBin(_selectedPath); e.Handled = true; }
            else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && !string.IsNullOrEmpty(_selectedPath)) { CopyToClipboard(_selectedPath, isCut: false); e.Handled = true; }
            else if (e.Key == Key.X && Keyboard.Modifiers == ModifierKeys.Control && !string.IsNullOrEmpty(_selectedPath)) { CopyToClipboard(_selectedPath, isCut: true); e.Handled = true; }
            else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control) { PasteFilesHere(); e.Handled = true; }
        }

        private void StartInlineRename(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            _selectedPath = path;
            _renameBox.Text = Path.GetFileName(path);
            _renameBar.Visibility = Visibility.Visible;
            _renameBox.Focus();
            _renameBox.SelectAll();
        }

        private void CommitInlineRename()
        {
            _renameBar.Visibility = Visibility.Collapsed;
            if (string.IsNullOrEmpty(_selectedPath)) return;
            string newName = (_renameBox.Text ?? "").Trim();
            if (string.IsNullOrEmpty(newName) || newName == Path.GetFileName(_selectedPath)) return;
            try
            {
                string dir = Path.GetDirectoryName(_selectedPath);
                string dst = Path.Combine(dir, newName);
                if (Directory.Exists(_selectedPath)) Directory.Move(_selectedPath, dst);
                else if (File.Exists(_selectedPath)) File.Move(_selectedPath, dst);
                _selectedPath = dst;
                RenderCurrentFolder();
                _statusRight.Text = $"Renamed → {newName}";
            }
            catch (Exception ex) { _statusRight.Text = "Rename gagal: " + ex.Message; }
        }

        private static void AddDockedDiv(DockPanel parent, Dock dock)
        {
            var d = new Border { Height = 1 };
            d.SetResourceReference(Border.BackgroundProperty, "Divider");
            DockPanel.SetDock(d, dock);
            parent.Children.Add(d);
        }

        private void AddNavItem(StackPanel parent, string label, string glyph, string path)
        {
            var g = new Grid();
            var bar = new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
            bar.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 6, 8, 6) };
            var gl = GlassUI.MakeText(glyph, 12, "TextSecondary"); gl.Width = 18;
            row.Children.Add(gl);
            row.Children.Add(GlassUI.MakeText(label, 12, "TextPrimary"));
            g.Children.Add(bar);
            g.Children.Add(row);

            var b = new Border { CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand, Child = g };
            b.MouseLeftButtonUp += (s, e) => NavigateTo(label, path);
            _navItems[label] = (b, bar, path);
            parent.Children.Add(b);
        }

        private void NavigateTo(string label, string path, bool pushHistory = true)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return;
            if (pushHistory && !string.IsNullOrEmpty(_currentPath) && !_currentPath.Equals(path, StringComparison.OrdinalIgnoreCase))
                _history.Push(_currentPath);
            _currentPath = path;
            _selectedPath = null;
            _selectedCard = null;
            _renameBar.Visibility = Visibility.Collapsed;
            _tabTitle.Text = label;
            _folderHeading.Text = label;
            _pathBox.Text = path;

            foreach (var kv in _navItems)
            {
                bool active = kv.Key == label || kv.Value.path.Equals(path, StringComparison.OrdinalIgnoreCase);
                if (active) kv.Value.item.SetResourceReference(Border.BackgroundProperty, "ActiveBg");
                else kv.Value.item.Background = Brushes.Transparent;
                kv.Value.bar.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
            }
            RenderCurrentFolder();
            ShowEmptyPreview();
        }

        private void GoBack()
        {
            if (_history.Count > 0)
            {
                string prev = _history.Pop();
                NavigateTo(Path.GetFileName(prev) is string n && n.Length > 0 ? n : prev, prev, pushHistory: false);
            }
            else GoUp();
        }

        private void GoUp()
        {
            if (string.IsNullOrEmpty(_currentPath)) return;
            var parent = Directory.GetParent(_currentPath);
            if (parent != null) NavigateTo(parent.Name, parent.FullName);
        }

        private void CreateNewFolder()
        {
            if (string.IsNullOrEmpty(_currentPath) || !Directory.Exists(_currentPath)) return;
            try
            {
                string baseName = "New Folder";
                string target = Path.Combine(_currentPath, baseName);
                int idx = 2;
                while (Directory.Exists(target)) target = Path.Combine(_currentPath, $"{baseName} ({idx++})");
                Directory.CreateDirectory(target);
                RenderCurrentFolder();
                StartInlineRename(target);
            }
            catch (Exception ex) { _statusRight.Text = "Gagal buat folder: " + ex.Message; }
        }

        private void CopyToClipboard(string path, bool isCut)
        {
            try
            {
                _cutSourcePath = isCut ? path : null;
                Clipboard.SetFileDropList(new StringCollection { path });
                _statusRight.Text = (isCut ? "Cut: " : "Copied: ") + Path.GetFileName(path);
            }
            catch { }
        }

        private static void CopyDirectoryRecursive(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            foreach (var f in Directory.GetFiles(srcDir))
                File.Copy(f, Path.Combine(dstDir, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(srcDir))
                CopyDirectoryRecursive(d, Path.Combine(dstDir, Path.GetFileName(d)));
        }

        private void PasteFilesHere()
        {
            if (string.IsNullOrEmpty(_currentPath) || !Directory.Exists(_currentPath)) return;
            try
            {
                if (!Clipboard.ContainsFileDropList()) { _statusRight.Text = "Clipboard kosong"; return; }
                int done = 0;
                foreach (string src in Clipboard.GetFileDropList())
                {
                    bool isMove = !string.IsNullOrEmpty(_cutSourcePath) && _cutSourcePath.Equals(src, StringComparison.OrdinalIgnoreCase);
                    string name = Path.GetFileName(src);
                    string dst = Path.Combine(_currentPath, name);
                    if (File.Exists(src))
                    {
                        if (isMove && src.Equals(dst, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!isMove && File.Exists(dst)) dst = Path.Combine(_currentPath, Path.GetFileNameWithoutExtension(name) + " - Copy" + Path.GetExtension(name));
                        if (isMove) File.Move(src, dst);
                        else File.Copy(src, dst, false);
                        done++;
                    }
                    else if (Directory.Exists(src))
                    {
                        if (src.Equals(dst, StringComparison.OrdinalIgnoreCase)) continue;
                        if (dst.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!isMove && Directory.Exists(dst)) dst = Path.Combine(_currentPath, name + " - Copy");
                        if (isMove) Directory.Move(src, dst);
                        else CopyDirectoryRecursive(src, dst);
                        done++;
                    }
                }
                _cutSourcePath = null;
                if (done > 0) { RenderCurrentFolder(); _statusRight.Text = $"{done} item ditempel"; }
            }
            catch (Exception ex) { _statusRight.Text = "Paste gagal: " + ex.Message; }
        }

        private void DeleteToRecycleBin(string path)
        {
            try
            {
                var res = MessageBox.Show($"Pindahkan '{Path.GetFileName(path)}' ke Recycle Bin?", "Glass File Explorer", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (res != MessageBoxResult.Yes) return;
                var op = new SHFILEOPSTRUCT { wFunc = FO_DELETE, pFrom = path + "\0\0", fFlags = (ushort)(FOF_ALLOWUNDO | FOF_NOCONFIRMATION) };
                if (SHFileOperation(ref op) == 0)
                {
                    _selectedPath = null;
                    RenderCurrentFolder();
                    ShowEmptyPreview();
                    _statusRight.Text = "Dipindahkan ke Recycle Bin";
                }
            }
            catch { }
        }

        private void OpenPath(string path)
        {
            if (Directory.Exists(path)) NavigateTo(Path.GetFileName(path) is string n && n.Length > 0 ? n : path, path);
            else if (File.Exists(path)) LaunchPath(path);
        }

        private static void LaunchPath(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
        }

        private void RenderCurrentFolder()
        {
            _fileGrid.Children.Clear();
            _fileList.Children.Clear();
            if (string.IsNullOrEmpty(_currentPath) || !Directory.Exists(_currentPath)) return;
            string q = (_searchBox.Text ?? "").Trim();
            var t1 = GlassUI.TextPrimary(_cfg.LightMode);

            int count = 0;
            try
            {
                var dirs = Directory.EnumerateDirectories(_currentPath)
                    .Where(d => (_showHiddenFiles || !Path.GetFileName(d).StartsWith(".")) && (string.IsNullOrEmpty(q) || Path.GetFileName(d).Contains(q, StringComparison.OrdinalIgnoreCase)))
                    .Select(d => new DirectoryInfo(d));

                dirs = _sortMode == 1 ? dirs.OrderByDescending(d => d.LastWriteTime) : dirs.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase);

                foreach (var di in dirs.Take(120))
                {
                    var item = _listView
                        ? MakeListRow(GlassUI.IconFolder(), di.Name, "Folder", di.LastWriteTime.ToString("dd/MM/yyyy HH:mm"), di.FullName)
                        : MakeFileCard(GlassUI.IconFolder(), di.Name, "Folder", di.FullName);
                    if (_listView) _fileList.Children.Add(item); else _fileGrid.Children.Add(item);
                    count++;
                }

                var files = Directory.EnumerateFiles(_currentPath)
                    .Where(f => (_showHiddenFiles || !Path.GetFileName(f).StartsWith(".")) && (string.IsNullOrEmpty(q) || Path.GetFileName(f).Contains(q, StringComparison.OrdinalIgnoreCase)))
                    .Select(f => new FileInfo(f));

                if (_sortMode == 1) files = files.OrderByDescending(f => f.LastWriteTime);
                else if (_sortMode == 2) files = files.OrderByDescending(f => f.Length);
                else files = files.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase);

                foreach (var fi in files.Take(160))
                {
                    string sz = fi.Length > 1048576 ? $"{fi.Length / 1048576.0:0.1} MB" : $"{Math.Max(1, fi.Length / 1024)} KB";
                    UIElement iconEl;
                    var nativeIcon = TaskbarSync.GetIconForPath(fi.FullName);
                    if (nativeIcon != null)
                    {
                        var img = new System.Windows.Controls.Image { Source = nativeIcon, Width = _listView ? 18 : 28, Height = _listView ? 18 : 28 };
                        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                        iconEl = img;
                    }
                    else
                    {
                        iconEl = GlassUI.MakePath("M6,3 H14 L19,8 V20 A1,1 0 0,1 18,21 H6 A1,1 0 0,1 5,20 V4 A1,1 0 0,1 6,3 Z", t1, null, 1.5, _listView ? 18 : 28);
                    }
                    var item = _listView
                        ? MakeListRow(iconEl, fi.Name, sz, fi.LastWriteTime.ToString("dd/MM/yyyy HH:mm"), fi.FullName)
                        : MakeFileCard(iconEl, fi.Name, sz, fi.FullName);
                    if (_listView) _fileList.Children.Add(item); else _fileGrid.Children.Add(item);
                    count++;
                }
            }
            catch { }
            _statusCount.Text = $"{count} items";
        }

        private Border MakeFileCard(UIElement icon, string name, string sub, string fullPath)
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new Border { Height = 32, Margin = new Thickness(0, 0, 0, 6), Child = icon });
            var nTxt = GlassUI.MakeText(name, 11.5, "TextPrimary", FontWeights.Medium);
            nTxt.TextTrimming = TextTrimming.CharacterEllipsis; nTxt.MaxWidth = 96; nTxt.HorizontalAlignment = HorizontalAlignment.Center;
            var sTxt = GlassUI.MakeText(sub, 10, "TextMuted");
            sTxt.HorizontalAlignment = HorizontalAlignment.Center; sTxt.Margin = new Thickness(0, 2, 0, 0);
            sp.Children.Add(nTxt);
            sp.Children.Add(sTxt);

            var card = new Border
            {
                Width = 114, Padding = new Thickness(8, 10, 8, 10), Margin = new Thickness(0, 0, 9, 9),
                CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = fullPath, Child = sp
            };
            WireItemBehavior(card, fullPath);
            return card;
        }

        private Border MakeListRow(UIElement icon, string name, string sizeStr, string dateStr, string fullPath)
        {
            var dp = new DockPanel();
            var dt = GlassUI.MakeText(dateStr, 10.5, "TextMuted", fontFamily: "Cascadia Code, Consolas");
            dt.Width = 116; dt.TextAlignment = TextAlignment.Right; dt.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(dt, Dock.Right);

            var sz = GlassUI.MakeText(sizeStr, 10.5, "TextSecondary", fontFamily: "Cascadia Code, Consolas");
            sz.Width = 68; sz.TextAlignment = TextAlignment.Right; sz.VerticalAlignment = VerticalAlignment.Center; sz.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(sz, Dock.Right);

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(new Border { Width = 22, Margin = new Thickness(0, 0, 8, 0), Child = icon });
            var nTxt = GlassUI.MakeText(name, 12, "TextPrimary", FontWeights.Medium);
            nTxt.TextTrimming = TextTrimming.CharacterEllipsis; nTxt.VerticalAlignment = VerticalAlignment.Center;
            left.Children.Add(nTxt);

            dp.Children.Add(dt);
            dp.Children.Add(sz);
            dp.Children.Add(left);

            var row = new Border
            {
                Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 3),
                CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
                BorderBrush = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = fullPath, Child = dp
            };
            WireItemBehavior(row, fullPath);
            return row;
        }

        private void WireItemBehavior(Border card, string fullPath)
        {
            card.SetResourceReference(Border.BackgroundProperty, "CardBg");
            card.MouseEnter += (s, e) =>
            {
                if (_selectedCard == card) return;
                card.SetResourceReference(Border.BackgroundProperty, "HoverBg");
                card.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
            };
            card.MouseLeave += (s, e) =>
            {
                if (_selectedCard == card) return;
                card.SetResourceReference(Border.BackgroundProperty, "CardBg");
                card.BorderBrush = Brushes.Transparent;
            };
            card.MouseLeftButtonDown += (s, e) =>
            {
                SelectCard(card, fullPath);
                if (e.ClickCount == 2) OpenPath(fullPath);
            };

            var ctx = new ContextMenu();
            var mOpen = new MenuItem { Header = "Open" }; mOpen.Click += (s, e) => OpenPath(fullPath);
            var mRen = new MenuItem { Header = "Rename (F2)" }; mRen.Click += (s, e) => StartInlineRename(fullPath);
            var mCut = new MenuItem { Header = "Cut (Ctrl+X)" }; mCut.Click += (s, e) => CopyToClipboard(fullPath, isCut: true);
            var mCopy = new MenuItem { Header = "Copy (Ctrl+C)" }; mCopy.Click += (s, e) => CopyToClipboard(fullPath, isCut: false);
            var mCopyPath = new MenuItem { Header = "Copy Path" }; mCopyPath.Click += (s, e) => { try { Clipboard.SetText(fullPath); _statusRight.Text = "Path disalin"; } catch { } };
            var mReveal = new MenuItem { Header = "Show in Windows Explorer" }; mReveal.Click += (s, e) => { try { Process.Start("explorer.exe", $"/select,\"{fullPath}\""); } catch { } };
            var mPs = new MenuItem { Header = "Open in PowerShell" }; mPs.Click += (s, e) =>
            {
                string dir = Directory.Exists(fullPath) ? fullPath : Path.GetDirectoryName(fullPath);
                try { Process.Start(new ProcessStartInfo("powershell.exe", $"-NoExit -Command \"Set-Location '{dir}'\"") { UseShellExecute = true }); } catch { }
            };
            var mDel = new MenuItem { Header = "Delete (Recycle Bin)" }; mDel.Click += (s, e) => DeleteToRecycleBin(fullPath);
            ctx.Items.Add(mOpen); ctx.Items.Add(mRen); ctx.Items.Add(new Separator());
            ctx.Items.Add(mCut); ctx.Items.Add(mCopy); ctx.Items.Add(mCopyPath); ctx.Items.Add(new Separator());
            ctx.Items.Add(mReveal); ctx.Items.Add(mPs); ctx.Items.Add(new Separator()); ctx.Items.Add(mDel);
            card.ContextMenu = ctx;
        }

        private void SelectCard(Border card, string fullPath)
        {
            if (_selectedCard != null && _selectedCard != card)
            {
                _selectedCard.SetResourceReference(Border.BackgroundProperty, "CardBg");
                _selectedCard.BorderBrush = Brushes.Transparent;
            }
            _selectedCard = card;
            _selectedPath = fullPath;
            card.SetResourceReference(Border.BackgroundProperty, "AccentFill");
            card.SetResourceReference(Border.BorderBrushProperty, "AccentBorder");
            _statusRight.Text = Path.GetFileName(fullPath);
            UpdatePreviewPane(fullPath);
        }

        private void ShowEmptyPreview()
        {
            _previewHost.Children.Clear();
            var h = GlassUI.MakeText("PREVIEW", 9.5, "TextMuted", FontWeights.SemiBold); h.Margin = new Thickness(0, 0, 0, 8);
            var t = GlassUI.MakeText("Pilih file gambar, teks, atau folder untuk melihat preview instan di sini.", 11, "TextSecondary");
            t.TextWrapping = TextWrapping.Wrap;
            _previewHost.Children.Add(h);
            _previewHost.Children.Add(t);
        }

        private void UpdatePreviewPane(string path)
        {
            if (!_showPreview) return;
            _previewHost.Children.Clear();
            var h = GlassUI.MakeText("INSTANT PREVIEW", 9.5, "TextMuted", FontWeights.SemiBold); h.Margin = new Thickness(0, 0, 0, 8);
            _previewHost.Children.Add(h);

            try
            {
                if (Directory.Exists(path))
                {
                    var di = new DirectoryInfo(path);
                    var iconBox = new Border { Height = 56, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 8), Child = GlassUI.IconFolder() };
                    _previewHost.Children.Add(iconBox);
                    var nm = GlassUI.MakeText(di.Name, 12.5, "TextPrimary", FontWeights.SemiBold); nm.TextWrapping = TextWrapping.Wrap;
                    _previewHost.Children.Add(nm);
                    int subCount = 0; try { subCount = Directory.EnumerateFileSystemEntries(path).Take(500).Count(); } catch { }
                    _previewHost.Children.Add(GlassUI.MakeText($"Folder · {subCount} items\nModified: {di.LastWriteTime:dd/MM/yyyy HH:mm}", 10.5, "TextSecondary"));
                    return;
                }

                if (!File.Exists(path)) return;
                var fi = new FileInfo(path);
                string ext = fi.Extension.ToLowerInvariant();
                string sz = fi.Length > 1048576 ? $"{fi.Length / 1048576.0:0.2} MB" : $"{Math.Max(1, fi.Length / 1024)} KB";

                if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".bmp" || ext == ".gif" || ext == ".webp")
                {
                    // Load into memory so Glass Explorer NEVER locks image files against Rename/Delete!
                    byte[] imgBytes = File.ReadAllBytes(path);
                    using var ms = new MemoryStream(imgBytes);
                    var bi = new BitmapImage();
                    bi.BeginInit(); bi.StreamSource = ms; bi.DecodePixelWidth = 320; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze();
                    var img = new System.Windows.Controls.Image { Source = bi, Stretch = Stretch.Uniform, MaxHeight = 165 };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    var imgCard = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 10), BorderThickness = new Thickness(1), Child = img };
                    imgCard.SetResourceReference(Border.BorderBrushProperty, "CardBorder");
                    _previewHost.Children.Add(imgCard);
                }
                else if (ext == ".txt" || ext == ".md" || ext == ".json" || ext == ".cs" || ext == ".js" || ext == ".ts" || ext == ".html" || ext == ".css" || ext == ".ps1" || ext == ".py" || ext == ".xml" || ext == ".log" || ext == ".ini")
                {
                    string snippet;
                    using (var sr = new StreamReader(path))
                    {
                        char[] buf = new char[1800];
                        int n = sr.Read(buf, 0, buf.Length);
                        snippet = new string(buf, 0, n);
                    }
                    var codeTxt = GlassUI.MakeText(snippet, 10, "TextPrimary", fontFamily: "Cascadia Code, Consolas");
                    codeTxt.TextWrapping = TextWrapping.Wrap;
                    var codeCard = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 10), MaxHeight = 200, BorderThickness = new Thickness(1), Child = codeTxt };
                    codeCard.SetResourceReference(Border.BackgroundProperty, "InputBg");
                    codeCard.SetResourceReference(Border.BorderBrushProperty, "Divider");
                    _previewHost.Children.Add(codeCard);
                }

                var nameLbl = GlassUI.MakeText(fi.Name, 12, "TextPrimary", FontWeights.SemiBold); nameLbl.TextWrapping = TextWrapping.Wrap; nameLbl.Margin = new Thickness(0, 0, 0, 4);
                _previewHost.Children.Add(nameLbl);
                _previewHost.Children.Add(GlassUI.MakeText($"Size: {sz}\nType: {ext}\nModified: {fi.LastWriteTime:dd/MM/yyyy HH:mm}", 10.5, "TextSecondary"));

                var openBtn = GlassUI.MakeGlassCardButton(GlassUI.MakeText("Open File", 11, "TextPrimary", FontWeights.SemiBold), () => LaunchPath(path), 8, new Thickness(10, 6, 10, 6), accentHighlight: true);
                openBtn.Margin = new Thickness(0, 10, 0, 0);
                _previewHost.Children.Add(openBtn);
            }
            catch { }
        }

        private void UpdateDriveCards()
        {
            _drivesWrap.Children.Clear();
            try
            {
                foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady))
                {
                    string rootPath = d.RootDirectory.FullName;
                    string label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? $"Local Disk ({d.Name.TrimEnd('\\')})" : $"{d.VolumeLabel} ({d.Name.TrimEnd('\\')})";
                    double total = d.TotalSize / 1073741824.0;
                    double free = d.AvailableFreeSpace / 1073741824.0;

                    var dStack = new StackPanel();
                    var dTop = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                    var typ = GlassUI.MakeText(d.DriveType.ToString(), 10, "TextMuted");
                    DockPanel.SetDock(typ, Dock.Right);
                    dTop.Children.Add(typ);
                    dTop.Children.Add(GlassUI.MakeText(label, 12, "TextPrimary", FontWeights.SemiBold));
                    dStack.Children.Add(dTop);

                    var dTrack = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), Margin = new Thickness(0, 0, 0, 6) };
                    dTrack.SetResourceReference(Border.BackgroundProperty, "TrackBg");
                    var dFill = new Border { Height = 5, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(10, 214.0 * ((total - free) / Math.Max(1, total))) };
                    dFill.SetResourceReference(Border.BackgroundProperty, "AccentGrad");
                    dTrack.Child = dFill;
                    dStack.Children.Add(dTrack);

                    dStack.Children.Add(GlassUI.MakeText($"{free:0} GB free of {total:0} GB", 10.5, "TextSecondary"));

                    var card = GlassUI.MakeGlassCardButton(dStack, () => NavigateTo(label, rootPath), radius: 11, padding: new Thickness(12, 10, 12, 10));
                    card.Width = 240;
                    card.Margin = new Thickness(0, 0, 10, 10);
                    _drivesWrap.Children.Add(card);
                }
            }
            catch { }
        }

        private void ToggleMaximize()
        {
            double pad = OpticalBackdrop.OpticalGlassCard.ShadowPad;
            if (!_isMax)
            {
                _restoreRect = new Rect(Left, Top, Width, Height);
                _isMax = true;
                Left = 10 - pad; Top = 10 - pad;
                Width = SystemParameters.PrimaryScreenWidth - 20 + pad * 2;
                Height = SystemParameters.PrimaryScreenHeight - 84 + pad * 2;
                _glassCard.SetCornerRadius(Math.Min(16, _cfg.CornerRadius));
            }
            else
            {
                _isMax = false;
                Left = _restoreRect.X; Top = _restoreRect.Y; Width = _restoreRect.Width; Height = _restoreRect.Height;
                _glassCard.SetCornerRadius(_cfg.CornerRadius);
            }
            _glassCard.UpdateGlass(this, _cfg, tintScale: 0.90, glassOpacity: 0.94);
        }

        private Border MakeWinCtrl(string glyph, Action onClick, bool isClose)
        {
            var t = GlassUI.MakeText(glyph, 11.5, "TextSecondary");
            t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            var b = new Border { Width = 32, Height = 26, CornerRadius = new CornerRadius(7), Margin = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent, Child = t };
            b.MouseEnter += (s, e) =>
            {
                if (isClose) { b.Background = GlassUI.Brush(Color.FromArgb(215, 232, 65, 66)); t.Foreground = Brushes.White; }
                else b.SetResourceReference(Border.BackgroundProperty, "HoverBg");
            };
            b.MouseLeave += (s, e) => { b.Background = Brushes.Transparent; t.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary"); };
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; onClick(); };
            return b;
        }

        public void ApplyTheme(ThemeConfig cfg)
        {
            _cfg = cfg;
            _glassCard.SetCornerRadius(cfg.CornerRadius);
            _glassCard.UpdateGlass(this, cfg, tintScale: 0.90, glassOpacity: 0.94);
            if (!string.IsNullOrEmpty(_currentPath)) RenderCurrentFolder();
        }
    }
}
