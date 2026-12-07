using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using BuildMaterialsShop.Helpers;
using BuildMaterialsShop.Windows;

namespace BuildMaterialsShop
{
    public partial class MainWindow : Window
    {
        private BuildMaterialsDBEntities db = new BuildMaterialsDBEntities();
        private List<Products> allProducts;
        private ProductEditWindow _editWindow;

        public MainWindow()
        {
            InitializeComponent();
            LoadData();
            ApplyRolePermissions();
        }

        private void LoadData()
        {
            lblFio.Text = CurrentUser.FullName + " (" + CurrentUser.RoleName + ")";
            allProducts = db.Products
                .Include("Categories")
                .Include("Manufacturers")
                .Include("Suppliers")
                .ToList();
            LoadManufacturerFilter();
            ApplyFiltersAndSort();
        }

        private void LoadManufacturerFilter()
        {
            cmbFilterManufacturer.Items.Clear();
            cmbFilterManufacturer.Items.Add(new ComboBoxItem { Content = "Все производители", IsSelected = true });
            var manufacturers = db.Manufacturers.OrderBy(m => m.ManufacturerName).ToList();
            foreach (var m in manufacturers)
            {
                cmbFilterManufacturer.Items.Add(new ComboBoxItem { Content = m.ManufacturerName });
            }
        }

        private void ApplyRolePermissions()
        {
            if (CurrentUser.IsManager || CurrentUser.IsAdmin)
            {
                btnOrders.Visibility = Visibility.Visible;
                pnlControls.Visibility = Visibility.Visible;
            }
            if (CurrentUser.IsAdmin)
            {
                btnAdd.Visibility = Visibility.Visible;
                btnDelete.Visibility = Visibility.Visible;
            }
        }

        private void ApplyFiltersAndSort()
        {
            if (allProducts == null) return;
            IEnumerable<Products> query = allProducts;

            string searchText = txtSearch.Text.Trim().ToLower();
            if (!string.IsNullOrEmpty(searchText))
            {
                query = query.Where(p =>
                    (p.ProductName != null && p.ProductName.ToLower().Contains(searchText)) ||
                    (p.SKU != null && p.SKU.ToLower().Contains(searchText)) ||
                    (p.Description != null && p.Description.ToLower().Contains(searchText)) ||
                    (p.Unit != null && p.Unit.ToLower().Contains(searchText)) ||
                    (p.Categories != null && p.Categories.CategoryName != null && p.Categories.CategoryName.ToLower().Contains(searchText)) ||
                    (p.Manufacturers != null && p.Manufacturers.ManufacturerName != null && p.Manufacturers.ManufacturerName.ToLower().Contains(searchText)) ||
                    (p.Suppliers != null && p.Suppliers.SupplierName != null && p.Suppliers.SupplierName.ToLower().Contains(searchText))
                );
            }

            if (cmbFilterManufacturer.SelectedItem is ComboBoxItem selectedManuf)
            {
                string manufName = selectedManuf.Content.ToString();
                if (manufName != "Все производители")
                {
                    query = query.Where(p => p.Manufacturers != null && p.Manufacturers.ManufacturerName == manufName);
                }
            }

            bool isAscending = true;
            if (cmbSortDir.SelectedItem is ComboBoxItem dirItem)
            {
                if (dirItem.Content.ToString() == "По убыванию") isAscending = false;
            }

            string sortBy = "По цене";
            if (cmbSortBy.SelectedItem is ComboBoxItem sortItem)
            {
                sortBy = sortItem.Content.ToString();
            }

            if (sortBy == "По цене")
                query = isAscending ? query.OrderBy(p => p.Price) : query.OrderByDescending(p => p.Price);
            else if (sortBy == "По скидке")
                query = isAscending ? query.OrderBy(p => p.Discount) : query.OrderByDescending(p => p.Discount);
            else if (sortBy == "По остатку")
                query = isAscending ? query.OrderBy(p => p.Quantity) : query.OrderByDescending(p => p.Quantity);

            icProducts.ItemsSource = query.ToList();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) { ApplyFiltersAndSort(); }
        private void CmbFilterManufacturer_SelectionChanged(object sender, SelectionChangedEventArgs e) { ApplyFiltersAndSort(); }
        private void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e) { ApplyFiltersAndSort(); }

        private void IcProducts_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!CurrentUser.IsAdmin) return;
            var selected = icProducts.SelectedItem as Products;
            if (selected == null) return;
            OpenEditWindow(selected);
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e) { OpenEditWindow(null); }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            var selectedProduct = icProducts.SelectedItem as Products;
            if (selectedProduct == null)
            {
                MessageBox.Show("Пожалуйста, выберите товар для удаления.", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            bool isInOrder = db.OrderDetails.Any(od => od.ProductID == selectedProduct.ProductID);
            if (isInOrder)
            {
                MessageBox.Show($"Нельзя удалить товар \"{selectedProduct.ProductName}\", так как он уже присутствует в оформленных заказах.", "Ошибка удаления", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            MessageBoxResult result = MessageBox.Show($"Вы действительно хотите безвозвратно удалить товар \"{selectedProduct.ProductName}\"?", "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    if (!string.IsNullOrEmpty(selectedProduct.Photo))
                    {
                        string fullPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", selectedProduct.Photo);
                        if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
                    }
                    db.Products.Remove(selectedProduct);
                    db.SaveChanges();
                    MessageBox.Show("Товар успешно удален из базы данных.", "Успех", MessageBoxButton.OK, MessageBoxImage.Information);
                    LoadData();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Произошла ошибка при удалении товара: " + ex.Message, "Ошибка базы данных", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            CurrentUser.Clear();
            LoginWindow login = new LoginWindow();
            login.Show();
            this.Close();
        }

        private void BtnOrders_Click(object sender, RoutedEventArgs e)
        {
            OrderListWindow ordersWin = new OrderListWindow();
            ordersWin.Show();
        }

        private void OpenEditWindow(Products product)
        {
            if (_editWindow != null && _editWindow.IsVisible)
            {
                MessageBox.Show("Окно редактирования уже открыто! Закройте его, чтобы продолжить.", "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
                _editWindow.Activate();
                return;
            }
            _editWindow = new ProductEditWindow(product);
            _editWindow.Owner = this;
            _editWindow.Closed += (s, args) => { _editWindow = null; LoadData(); };
            _editWindow.Show();
        }
    }
}