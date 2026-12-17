using Microsoft.Win32;
using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;
using MiracleShoe.Desktop.Services;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace MiracleShoe.Desktop.Windows;

public partial class ProductEditWindow : Window
{
    private readonly int? _productId;
    private readonly ObservableCollection<CompositionSelection> _compositions = [];
    private readonly ObservableCollection<SizeStockDto> _sizeStocks = [];
    private static readonly string ProjectImagesFolder =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Images");

    private string? _selectedImageFileName;
    private bool _isInitializing = true;

    private static readonly string ImagesFolder =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Images");

    private const string PlaceholderPackUri = "pack://application:,,,/Resources/picture.png";
    private const string ImagesPackPrefix = "pack://application:,,,/Resources/Images/";

    public ProductEditWindow(int? productId = null)
    {
        InitializeComponent();

        _productId = productId;

        CompositionsItemsControl.ItemsSource = _compositions;
        SizesDataGrid.ItemsSource = _sizeStocks;

        Title = _productId.HasValue
            ? "Чудо Обувь — Редактирование товара"
            : "Чудо Обувь — Добавление товара";

        HeaderTitleTextBlock.Text = _productId.HasValue
            ? "Редактирование товара"
            : "Добавление товара";

        Loaded += ProductEditWindow_Loaded;
    }

    private async void ProductEditWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadLookupsAsync();

            if (_productId.HasValue)
            {
                IdPanel.Visibility = Visibility.Visible;
                IdTextBox.Text = _productId.Value.ToString();

                await LoadProductAsync(_productId.Value);
            }
            else
            {
                IdPanel.Visibility = Visibility.Collapsed;
                InitializeEmptyProduct();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при загрузке формы: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private async Task LoadLookupsAsync()
    {
        var lookups = await ProductManagerService.GetLookupsAsync();

        CategoryComboBox.ItemsSource = null;
        CategoryComboBox.ItemsSource = lookups.Categories;
        CategoryComboBox.SelectedValuePath = "Id";

        ProdactionComboBox.ItemsSource = null;
        ProdactionComboBox.ItemsSource = lookups.Prodactions;
        ProdactionComboBox.SelectedValuePath = "Id";

        _compositions.Clear();
        foreach (var comp in lookups.Compositions)
        {
            _compositions.Add(new CompositionSelection
            {
                Id = comp.Id,
                Name = comp.Name,
                IsSelected = false
            });
        }

        _sizeStocks.Clear();
        foreach (var size in lookups.Sizes)
        {
            _sizeStocks.Add(new SizeStockDto
            {
                SizeId = size.Id,
                SizeValue = size.Name,
                Quantity = 0
            });
        }
    }

    private void InitializeEmptyProduct()
    {
        NameTextBox.Text = string.Empty;
        DescriptionTextBox.Text = string.Empty;
        PriceTextBox.Text = "0";
        CategoryComboBox.SelectedIndex = -1;
        ProdactionComboBox.SelectedIndex = -1;

        _selectedImageFileName = null;
        SetPreviewFromPack(PlaceholderPackUri);
        PhotoFileNameTextBlock.Text = "Файл не выбран";
    }

    private async Task LoadProductAsync(int productId)
    {
        var dto = await ProductManagerService.GetProductForEditAsync(productId);

        NameTextBox.Text = dto.Name ?? string.Empty;
        DescriptionTextBox.Text = dto.Description ?? string.Empty;
        PriceTextBox.Text = dto.Price.ToString("0.##");

        CategoryComboBox.SelectedValue = dto.CategoryId;
        ProdactionComboBox.SelectedValue = dto.ProdactionsId;

        var selectedIds = new HashSet<int>(dto.CompositionIds ?? new List<int>());
        foreach (var comp in _compositions)
        {
            comp.IsSelected = selectedIds.Contains(comp.Id);
        }

        var stockBySize = (dto.SizeStocks ?? [])
            .GroupBy(s => s.SizeId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

        foreach (var sizeStock in _sizeStocks)
        {
            if (stockBySize.TryGetValue(sizeStock.SizeId, out int qty))
            {
                sizeStock.Quantity = qty;
            }
            else
            {
                sizeStock.Quantity = 0;
            }
        }

        SizesDataGrid.Items.Refresh();

        _selectedImageFileName = string.IsNullOrWhiteSpace(dto.Image) ? null : dto.Image;
        SetPreviewForExisting(_selectedImageFileName);
    }


    private void SetPreviewFromPack(string packUri)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(packUri, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            PreviewImage.Source = bitmap;
        }
        catch
        {
            PreviewImage.Source = null;
        }
    }

    private void SetPreviewForExisting(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            SetPreviewFromPack(PlaceholderPackUri);
            PhotoFileNameTextBlock.Text = "Файл не выбран";
            return;
        }

        try
        {
            string projectPath = Path.Combine(ProjectImagesFolder, fileName);
            if (File.Exists(projectPath))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(projectPath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                PreviewImage.Source = bitmap;
                PhotoFileNameTextBlock.Text = fileName;
                return;
            }
        }
        catch
        {
        }

        try
        {
            string binPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "Resources", "Images", fileName);
            if (File.Exists(binPath))
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(binPath, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                PreviewImage.Source = bitmap;
                PhotoFileNameTextBlock.Text = fileName;
                return;
            }
        }
        catch
        {
        }

        try
        {
            SetPreviewFromPack(ImagesPackPrefix + fileName);
            PhotoFileNameTextBlock.Text = fileName;
        }
        catch
        {
            SetPreviewFromPack(PlaceholderPackUri);
            PhotoFileNameTextBlock.Text = "Файл не найден";
        }
    }

    private void ChoosePhotoButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбор изображения товара",
            Filter = "Изображения|*.png;*.jpg;*.jpeg",
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            string sourcePath = dialog.FileName;
            string fileName = Path.GetFileName(sourcePath);

            Directory.CreateDirectory(ProjectImagesFolder);

            string targetPath = Path.Combine(ProjectImagesFolder, fileName);

            if (File.Exists(targetPath) &&
                !string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(targetPath), StringComparison.OrdinalIgnoreCase))
            {
                string baseName = Path.GetFileNameWithoutExtension(fileName);
                string extension = Path.GetExtension(fileName);
                string uniqueName = $"{baseName}_{DateTime.Now:yyyyMMddHHmmss}{extension}";
                targetPath = Path.Combine(ProjectImagesFolder, uniqueName);
                fileName = uniqueName;
            }

            File.Copy(sourcePath, targetPath, overwrite: true);

            _selectedImageFileName = fileName;

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(targetPath, UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            PreviewImage.Source = bitmap;

            PhotoFileNameTextBlock.Text = fileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить изображение: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void QuantityCellTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
    }

    private void QuantityCellTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (sender is not TextBox textBox || textBox.DataContext is not SizeStockDto item)
        {
            return;
        }

        if (!int.TryParse(textBox.Text.Trim(), out int value) || value < 0)
        {
            MessageBox.Show(
                "Количество должно быть неотрицательным целым числом.",
                "Некорректное количество",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            textBox.Text = item.Quantity.ToString();
            return;
        }

        if (value != item.Quantity)
        {
            item.Quantity = value;
        }
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateForm(out string? errorMessage, out decimal price))
        {
            MessageBox.Show(
                errorMessage ?? "Проверьте корректность введённых данных.",
                "Проверка данных",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        SaveButton.IsEnabled = false;

        try
        {
            var dto = new ProductEditDto
            {
                Id = _productId ?? 0,
                Name = NameTextBox.Text.Trim(),
                Description = string.IsNullOrWhiteSpace(DescriptionTextBox.Text)
                    ? null
                    : DescriptionTextBox.Text.Trim(),
                Image = _selectedImageFileName!,
                Price = price,
                CategoryId = CategoryComboBox.SelectedValue is int catId ? catId : 0,
                ProdactionsId = ProdactionComboBox.SelectedValue is int prodId ? prodId : 0,
                CompositionIds = _compositions
                    .Where(c => c.IsSelected)
                    .Select(c => c.Id)
                    .ToList(),
                SizeStocks = _sizeStocks
                    .Select(s => new SizeStockDto
                    {
                        SizeId = s.SizeId,
                        SizeValue = s.SizeValue,
                        Quantity = s.Quantity
                    })
                    .ToList()
            };

            await ProductManagerService.SaveProductAsync(dto);

            MessageBox.Show(
                "Товар успешно сохранён!",
                "Сохранение",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось сохранить товар: {ex.Message}",
                "Ошибка сохранения",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private bool ValidateForm(out string? errorMessage, out decimal price)
    {
        errorMessage = null;
        price = 0m;

        if (string.IsNullOrWhiteSpace(NameTextBox.Text))
        {
            errorMessage = "Введите наименование товара.";
            return false;
        }

        if (CategoryComboBox.SelectedValue is not int categoryId || categoryId <= 0)
        {
            errorMessage = "Выберите категорию товара.";
            return false;
        }

        if (ProdactionComboBox.SelectedValue is not int prodactionId || prodactionId <= 0)
        {
            errorMessage = "Выберите производителя товара.";
            return false;
        }

        string priceText = PriceTextBox.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(priceText, System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out price) || price < 0)
        {
            errorMessage = "Введите корректную цену (неотрицательное число).";
            return false;
        }

        if (_sizeStocks.Any(s => s.Quantity < 0))
        {
            errorMessage = "Количество на складе не может быть отрицательным.";
            return false;
        }

        return true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
    }
}