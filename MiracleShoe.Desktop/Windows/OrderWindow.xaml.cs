using MiracleShoe.Desktop.DTOs;
using MiracleShoe.Desktop.Models;
using MiracleShoe.Desktop.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MiracleShoe.Desktop.Windows;

public partial class OrdersWindow : Window
{
    private readonly ObservableCollection<OrderItemDto> _editingItems = [];
    private List<OrderDto> _orders = new();
    private OrderDto? _selectedOrder;
    private DateTime? _editingOrderDate;
    private bool _isLoading;
    private bool _suppressQuantityEvents;

    public OrdersWindow()
    {
        InitializeComponent();
        OrderItemsDataGrid.ItemsSource = _editingItems;
        Loaded += OrdersWindow_Loaded;
    }

    private async void OrdersWindow_Loaded(object sender, RoutedEventArgs e)
    {
        await LoadOrdersAsync();
    }

    private async System.Threading.Tasks.Task LoadOrdersAsync()
    {
        _isLoading = true;
        try
        {
            var orders = await OrderService.GetAllOrdersAsync();
            _orders = orders;

            OrdersDataGrid.ItemsSource = null;
            OrdersDataGrid.ItemsSource = orders;

            OrdersCountTextBlock.Text = $"Всего заказов: {orders.Count}";

            _selectedOrder = null;
            _editingOrderDate = null;
            _editingItems.Clear();
            EditingOrderTitleTextBlock.Text = "Выберите заказ для редактирования";
            EditingOrderTotalTextBlock.Text = "Итого по заказу: 0,00 ₽";
            OrderDatePanel.Visibility = Visibility.Collapsed;
            SaveChangesButton.IsEnabled = false;
            ReloadOrderButton.IsEnabled = false;
            DeleteOrderButton.IsEnabled = false;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось загрузить список заказов: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void OrdersDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        if (OrdersDataGrid.SelectedItem is not OrderDto order)
        {
            _selectedOrder = null;
            _editingOrderDate = null;
            _editingItems.Clear();
            EditingOrderTitleTextBlock.Text = "Выберите заказ для редактирования";
            EditingOrderTotalTextBlock.Text = "Итого по заказу: 0,00 ₽";
            OrderDatePanel.Visibility = Visibility.Collapsed;
            SaveChangesButton.IsEnabled = false;
            ReloadOrderButton.IsEnabled = false;
            DeleteOrderButton.IsEnabled = false;
            return;
        }

        _selectedOrder = order;
        LoadEditingItems(order);
    }

    private void LoadEditingItems(OrderDto order)
    {
        _suppressQuantityEvents = true;

        _editingItems.Clear();
        foreach (var item in order.Items)
        {
            _editingItems.Add(new OrderItemDto
            {
                ItemId = item.ItemId,
                ProductName = item.ProductName,
                ProductionName = item.ProductionName,
                SizeValue = item.SizeValue,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            });
        }

        _suppressQuantityEvents = false;

        _editingOrderDate = order.OrderDate;
        OrderDatePicker.SelectedDate = order.OrderDate;
        OrderDatePanel.Visibility = AuthService.IsAdmin ? Visibility.Visible : Visibility.Collapsed;

        EditingOrderTitleTextBlock.Text = $"Состав заказа № {order.Id}";
        SaveChangesButton.IsEnabled = true;
        ReloadOrderButton.IsEnabled = true;
        DeleteOrderButton.IsEnabled = true;

        RecalculateEditingTotal();
        OrderItemsDataGrid.Items.Refresh();
    }

    private void OrderDatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!AuthService.IsAdmin)
        {
            return;
        }

        _editingOrderDate = OrderDatePicker.SelectedDate;
    }

    private void QuantityCellTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressQuantityEvents)
        {
            return;
        }

        RecalculateEditingTotal();
    }

    private void QuantityCellTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suppressQuantityEvents)
        {
            return;
        }

        if (sender is not TextBox textBox || textBox.DataContext is not OrderItemDto item)
        {
            return;
        }

        if (!int.TryParse(textBox.Text.Trim(), out int value) || value <= 0)
        {
            MessageBox.Show(
                "Количество должно быть положительным целым числом.",
                "Некорректное количество",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);

            _suppressQuantityEvents = true;
            textBox.Text = item.Quantity.ToString();
            _suppressQuantityEvents = false;
            return;
        }

        if (value != item.Quantity)
        {
            item.Quantity = value;
        }

        RecalculateEditingTotal();
        OrderItemsDataGrid.Items.Refresh();
    }

    private void RemoveOrderItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || button.Tag is not OrderItemDto item)
        {
            return;
        }

        _editingItems.Remove(item);
        RecalculateEditingTotal();
        OrderItemsDataGrid.Items.Refresh();
    }

    private void RecalculateEditingTotal()
    {
        decimal total = _editingItems.Sum(i => i.Quantity * i.UnitPrice);
        EditingOrderTotalTextBlock.Text = $"Итого по заказу: {total:N2} ₽";
    }

    private async void SaveChangesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedOrder is null)
        {
            MessageBox.Show(
                "Выберите заказ.",
                "Сохранение",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        if (_editingItems.Any(i => i.Quantity <= 0))
        {
            MessageBox.Show(
                "Количество по всем позициям должно быть положительным.",
                "Сохранение",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        SaveChangesButton.IsEnabled = false;

        try
        {
            var updatedItems = _editingItems.Select(i => new OrderItemDto
            {
                ItemId = i.ItemId,
                ProductName = i.ProductName,
                ProductionName = i.ProductionName,
                SizeValue = i.SizeValue,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice
            }).ToList();

            DateTime? newDate = AuthService.IsAdmin ? _editingOrderDate : null;

            await OrderService.UpdateOrderAsync(_selectedOrder.Id, updatedItems, newDate);

            MessageBox.Show(
                "Заказ успешно обновлён!",
                "Сохранение",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await LoadOrdersAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось обновить заказ: {ex.Message}",
                "Ошибка сохранения",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SaveChangesButton.IsEnabled = _selectedOrder is not null;
        }
    }

    private void ReloadOrderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedOrder is null)
        {
            return;
        }

        LoadEditingItems(_selectedOrder);
    }

    private async void DeleteOrderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedOrder is null)
        {
            MessageBox.Show(
                "Выберите заказ для удаления.",
                "Удаление заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"Удалить заказ № {_selectedOrder.Id} и вернуть товары на склад?",
            "Удаление заказа",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        DeleteOrderButton.IsEnabled = false;

        try
        {
            await OrderService.DeleteOrderAsync(_selectedOrder.Id);

            MessageBox.Show(
                "Заказ удалён, товары возвращены на склад.",
                "Удаление заказа",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            await LoadOrdersAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Не удалось удалить заказ: {ex.Message}",
                "Ошибка удаления",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            DeleteOrderButton.IsEnabled = _selectedOrder is not null;
        }
    }

    private void NewOrderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var checkoutWindow = new CheckoutWindow
            {
                Owner = this
            };

            bool? result = checkoutWindow.ShowDialog();
            if (result == true)
            {
                _ = LoadOrdersAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Ошибка при открытии окна нового заказа: {ex.Message}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}