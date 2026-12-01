using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class ChangeRouteImageViewModel : DialogViewModel<RouteImageChange>
{
    private static readonly string[] ImagePatterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"];

    private readonly IRouteImageEncoder _encoder;
    private readonly IStoragePickerService _picker;
    private readonly IClipboardService _clipboard;

    public ChangeRouteImageViewModel(
        RouteViewModel route,
        IRouteService routes,
        IRouteImageEncoder encoder,
        IStoragePickerService picker,
        IClipboardService clipboard)
    {
        _encoder = encoder;
        _picker = picker;
        _clipboard = clipboard;
        CurrentImage = route.ImageBitmap;
        HasReplacedImage = routes.HasReplacedImage(route.Model);
        IsDlc = route.Origin.Source is ContentSource.Dlc;
        IsWorkshopItem = route.Origin.Source is ContentSource.Workshop;
    }

    public Bitmap? CurrentImage { get; }

    public bool HasReplacedImage { get; }

    public bool IsDlc { get; }

    public bool IsWorkshopItem { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSource))]
    [NotifyPropertyChangedFor(nameof(ShowsDropZone))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial Bitmap? Source { get; private set; }

    [ObservableProperty]
    public partial double CropPosition { get; set; } = 0.5;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SizesText))]
    [NotifyPropertyChangedFor(nameof(IsLowResolution))]
    [NotifyPropertyChangedFor(nameof(LowResolutionText))]
    public partial PixelRect Crop { get; private set; }

    [ObservableProperty]
    public partial IImage? Preview { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    public bool HasSource => Source is not null;

    public bool ShowsDropZone => Source is null;

    public bool HasError => ErrorMessage is not null;

    public bool IsLowResolution => HasSource && Crop.Width < RouteImageFrame.SharpWidth;

    public string? LowResolutionText => IsLowResolution
        ? string.Format(Strings.image_low_resolution.CurrentValue, Crop.Width, Crop.Height)
        : null;

    public string? SizesText
    {
        get
        {
            if (Source is null)
            {
                return null;
            }

            var outputSize = RouteImageFrame.GetOutputSize(Crop);
            var sourceSize = Source.PixelSize;

            return string.Format(
                Strings.route_image_sizes.CurrentValue,
                sourceSize.Width,
                sourceSize.Height,
                outputSize.Width,
                outputSize.Height);
        }
    }

    public void Open(string path)
    {
        var bitmap = _encoder.Open(path);

        if (bitmap is null)
        {
            ErrorMessage = string.Format(Strings.image_unreadable.CurrentValue, Path.GetFileName(path));

            return;
        }

        ShowSource(bitmap);
    }

    [RelayCommand]
    private async Task ChooseImage()
    {
        var imageFiles = new FileTypeFilter(Strings.image_files.CurrentValue, ImagePatterns);
        var path = await _picker.PickFile(Strings.choose_image_title.CurrentValue, imageFiles);

        if (path is not null)
        {
            Open(path);
        }
    }

    [RelayCommand]
    private async Task PasteImage()
    {
        var bitmap = await _clipboard.GetBitmap();
        var canFrame = bitmap is not null && RouteImageFrame.CanFrame(bitmap.PixelSize);

        if (canFrame)
        {
            ShowSource(bitmap!);

            return;
        }

        bitmap?.Dispose();

        // File managers copy a file rather than its pixels.
        var copiedFilePath = await _clipboard.GetFilePath();

        if (copiedFilePath is not null)
        {
            Open(copiedFilePath);

            return;
        }

        ErrorMessage = Strings.clipboard_has_no_image.CurrentValue;
    }

    [RelayCommand(CanExecute = nameof(HasSource))]
    private void Save()
    {
        var image = _encoder.Encode(Source!, Crop);

        Close(new RouteImageChange { Image = image });
    }

    [RelayCommand]
    private void RestoreOriginal()
    {
        Close(RouteImageChange.RestoreOriginal);
    }

    partial void OnCropPositionChanged(double value)
    {
        UpdateCrop();
    }

    protected override void OnDeactivated()
    {
        Preview = null;
        Source?.Dispose();
    }

    private void ShowSource(Bitmap bitmap)
    {
        var replacedSource = Source;

        ErrorMessage = null;
        Source = bitmap;
        CropPosition = 0.5;
        UpdateCrop();

        replacedSource?.Dispose();
    }

    private void UpdateCrop()
    {
        if (Source is null)
        {
            return;
        }

        Crop = RouteImageFrame.GetCrop(Source.PixelSize, CropPosition);
        Preview = new CroppedBitmap(Source, Crop);
    }
}
