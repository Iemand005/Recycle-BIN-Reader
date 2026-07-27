using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Threading.Tasks;
using System.Threading;
using System.Drawing;
//using System.IO;

namespace RecycleBINReader
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public static RecycleBinManager recycleBinManager = new RecycleBinManager();
        public MainWindow()
        {
            InitializeComponent();
            //BitmapSource source = ShellIconManager.GetIconBitmapSourceFromPath(@"C:\$Recycle.Bin\S-1-5-21-3568207932-3358926821-2930655220-1004\$R1I77V8", true, false);
            //source = ShellIconManager.GetIconBitmapSourceFromPath(@"C:\GOG Games\Rain World", true, false);
            //testImage.Source = source;
            List<RecycleBinDrive> drives = recycleBinManager.GetRecycleBinDrives();
            driveLetterComboBox.ItemsSource = drives;
            driveLetterComboBox.SelectedIndex = 0;
        }
        private void Scan(object sender, RoutedEventArgs e)
        {
            Scan();
        }

        private void Scan()
        {
            scanProgress.Visibility = Visibility.Visible;
            recyclerList.Items.Clear();

            RecycleBinDrive selectedLetter = (RecycleBinDrive)driveLetterComboBox.SelectedItem;
            selectedLetter = (RecycleBinDrive)driveLetterComboBox.SelectedItem;
            Task.Factory.StartNew(() =>
            {
                recycleBinManager.ScanRecyclers(selectedLetter.Letter, (int max, int progress, RecycleBin recycleBin) =>
                {
                    this.Dispatcher.Invoke(new Action(() =>
                    {
                        if (!(recycleBin.Info.RecycledFileCount == 0 && recycleBin.Info.InfoFileCount == 0 && recycleBin.Info.DirectoryCount == 0)) recyclerList.Items.Add(recycleBin);
                        scanProgress.Maximum = max;
                        scanProgress.Value = progress;
                    }));
                });
                this.Dispatcher.Invoke(new Action(() =>
                {
                    scanProgress.Visibility = Visibility.Hidden;
                }));
            });
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {

        }

        private void OpenDirectory(object sender, RoutedEventArgs e)
        {
            OpenDirectory();
        }

        private void OpenDirectory()
        {
            RecycleBin recycler = recyclerList.SelectedItem as RecycleBin;
            if (recycler != null)
            {
                scanProgress.Visibility = Visibility.Visible;
                fileList.Items.Clear();
                Task.Factory.StartNew(() =>
                {
                    try
                    {
                        recycler.GetRecycledFiles((int max, int current, RecycleBinFile recycleBinFile) =>
                    {
                        this.Dispatcher.Invoke(new Action(() =>
                        {
                            //Icon icon;
                            //if(recycleBinFile.IsDataPresent)icon = System.Drawing.Icon.ExtractAssociatedIcon(recycleBinFile.RecycledFullName);
                            if (recycleBinFile.IsRecycledFile) fileList.Items.Add(recycleBinFile);
                            scanProgress.Maximum = max;
                            scanProgress.Value = current;
                        }));
                    });
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        MessageBox.Show(ex.Message, "Insufficient access", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Unknown exception", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
                scanProgress.Visibility = Visibility.Hidden;
            }
        }

        private void recyclerList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            RecycleBin a = ((FrameworkElement)e.OriginalSource).DataContext as RecycleBin;
            if (a == recyclerList.SelectedItem as RecycleBin) OpenDirectory();//{
                //MessageBox.Show(a.ToString());
        }

        private void fileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ContextMenu cm = (ContextMenu)Resources["contextMenu"];
            ContextMenu = cm;
        }

        private void MenuItem_Click(object sender, RoutedEventArgs e)
        {
            var file = fileList.SelectedItem as RecycleBinFile;
            Clipboard.SetText(file.RecycledFullName);
        }

        private void checkBox1_Checked(object sender, RoutedEventArgs e)
        {
            Scan();
        }
    }
}
