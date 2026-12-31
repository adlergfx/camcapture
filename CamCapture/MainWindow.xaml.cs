//using AForge.Video.DirectShow;
using CamCapture.core;
using Microsoft.Win32;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using ZXing.Windows.Compatibility;
using ZXing;

namespace CamCapture;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window, INotifyPropertyChanged
{
    public event PropertyChangedEventHandler ? PropertyChanged;
    private ICameraManager cameraManager;
    private String folder = ""; 
    private HTTPServer server;
    private REST rest;
    private bool preview = false;
    private string? captureName;
    private REST.Code code = null;

    private BarcodeReader barcodeReader;
    private CaptureQueue queue;
    private TimeStamp timestamp;

    private const string SYM_START = "4";
    private const string SYM_STOP  = "<";
    private const string DEF_PREFIX = "";
//    private const string DATE_FORMAT = "yyyyMMddHHmmss";

 


    public MainWindow()
    {
        timestamp = new TimeStamp();
        Log.Create("camcapturelog.txt");
        Log.Get().OnLogEvent += MainWindow_OnLogEvent;

        barcodeReader = new BarcodeReader();
        queue = new CaptureQueue();

        DataContext = this;
        cameraManager = new DSCameraManager();
        cameraManager.SetFrameListener(CameraManager_OnFrame);

        InitializeComponent();

        string[] args = Environment.GetCommandLineArgs();
        string staticPath = "public_html";
        if (args != null && args.Length > 1)
        {
            if (Directory.Exists(staticPath)) staticPath = args[1];
        }

        server = new  HTTPServer(staticPath);
        rest = new REST(server);
        rest.CaptureFunc = onCapture;
        rest.QueryFunc = onList;
        rest.ImageFunc = onImage;
        rest.CodeFunc = onCode;
        
        tbServer_TextChanged(null, null);
        getCameras();

        System.Collections.IDictionary props = Application.Current.Properties;
        if (props.Contains("ImageFolder")) Folder = props["ImageFolder"].ToString();
        if (props.Contains("port")) tbServer.Text  = props["port"].ToString();

    }

    private REST.Code onCode()
    {
        return code;
    }

    private void MainWindow_OnLogEvent(Log.LogLevel level, string message)
    {
        if (level == Log.LogLevel.Error)
            sbStatusMessage.Content = message;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private string ? onImage(string filename)
    {
        if (filename == null)
        {
            return new DirectoryInfo(folder)
                .EnumerateFiles($"*.png")
                .MaxBy(f => f.CreationTimeUtc)
                ?.FullName;
        }
        string path = System.IO.Path.Combine(folder, filename);
        if (!File.Exists(path)) return null;
        return path;
    }

    public bool IsFolderEditable
    {
        get => !IsCameraEnabled && !(server?.IsConnected ?? false);
    }

    private bool HasCapture
    {
        get => captureName != null;
    }

    /*
    public bool IsCameraDisabled
    {
        get => !IsCameraEnabled;
    }*/

    public bool IsCameraEnabled
    {
        get => cameraManager.IsActive;
    }

    public bool CanTakeImage
    {
        get => IsCameraEnabled && Directory.Exists(folder);
    }


    public string Folder
    {
        get => folder;
        set
        {
            if (value == null) return;
            folder = value;
            Application.Current.Properties["ImageFolder"] = folder;
            OnPropertyChanged(nameof(CanTakeImage));
            OnPropertyChanged(nameof(Folder));
        }
    }

    public bool Preview
    {
        get => preview;
        set => preview = value;
    }

    private string[] onList(string ? prefix, string ? from, string ? to)
    {
        
        string[] files = [];
        try
        {
            files = Directory.GetFiles(Folder);
        } catch ( Exception e )
        {
            Log.Error("Capture directory invalid");
            return files;
        }

        // get all images
        List<string> pngs = files.Where((f)=>f.ToLower().EndsWith(".png")).Select((s)=>System.IO.Path.GetFileName(s)).ToList();   

        // if no query params return all images
        if (string.IsNullOrEmpty(prefix) && string.IsNullOrEmpty(from) && string.IsNullOrEmpty(to)) return pngs.ToArray();

        List<string> result = new List<string>();

        foreach (string file in pngs)
        {
            FileInfo fi = new FileInfo(file);
            string name = System.IO.Path.GetFileNameWithoutExtension(fi.Name);    // stip extension

            string[] parts = name.Split('_');
            string fprefix = parts[0];
            string fts = parts[1];
            int n = fts.Length;

            if (!string.IsNullOrEmpty(prefix))
                if (prefix != fprefix) continue;

            if (!string.IsNullOrEmpty(from))
            {
                string prfrom = (from + new string('0', n)).Substring(0, n);
                if (string.Compare(fts, prfrom) < 0) continue;                
            }
            
            if (!string.IsNullOrEmpty(to))
            {
                string prto = (to + new string('0', n)).Substring(0, n);
                if (string.Compare(fts, prto) > 0) continue;                
            }
           
            result.Add(file);
        }

        return result.ToArray();
    }

    private string ? onCapture(string ? prefix)
    {
        if (!CanTakeImage) return null;

        captureName = createCaptureName(prefix);
        return System.IO.Path.GetFileName(captureName);
    }


    private void getCameras()
    {
        cbCams.Items.Clear();
        foreach (string cam in cameraManager.Cameras)
        {
            cbCams.Items.Add(cam);
        }
    }

#pragma warning disable 8602  // Dereference NULL
    private void StartCamera()
    {
        if (IsCameraEnabled && cbCams.SelectedIndex >= 0) return;
        cameraManager.Start(cbCams.SelectedIndex, cbResolution.SelectedItem as IVideoCap);
        OnPropertyChanged(nameof(IsFolderEditable));
        OnPropertyChanged(nameof(IsCameraEnabled));
        OnPropertyChanged(nameof(CanTakeImage));
        image.Visibility = Visibility.Visible;
        btnPlay.Content = SYM_STOP;

    }

    private void StopCamera()
    {
        cameraManager.Stop();
        OnPropertyChanged(nameof(IsFolderEditable));
        OnPropertyChanged(nameof(IsCameraEnabled));
        OnPropertyChanged(nameof(CanTakeImage));
        image.Visibility = Visibility.Hidden;
        btnPlay.Content = SYM_START;
    }
#pragma warning restore

    private void btnPlay_Click(object sender, RoutedEventArgs e)
    {
        if (IsCameraEnabled)
            StopCamera();
        else
            StartCamera();
    }

    private async void CameraManager_OnFrame(Bitmap bmp, BitmapImage bi)
    {
        if (HasCapture)
        {
            queue.Add(new CaptureQueue.Data(bmp, captureName));
            captureName = null;
        }

        if (Preview)
        {
            Result res = barcodeReader.Decode(bmp);
            if (res != null)
            {
                code = new REST.Code( 
                    res.Text, 
                    res.Timestamp.ToString()
                );
            }
            
            Dispatcher.Invoke(() =>
            {
                if (image == null) return; // which can be in bad timings while closing applications
                image.Visibility = Visibility.Visible;
                image.Source = bi;
            });
        }
    }


    /// <summary>
    /// Will create a capture name. Capturing is only possible if a valid folder exists
    /// </summary>
    /// <param name="prefix">optional file prefix</param>
    /// <returns>absolut path where file should be stored</returns>
    private string ? createCaptureName(string? prefix)
    {
        if (folder == null) return null;    // we can not capture
        string ts = timestamp.Now();
        string pre = DEF_PREFIX;
        if (prefix != null) pre = prefix.Replace('_', '-');
        
        
        string path = System.IO.Path.Combine(folder, $"{pre}_{ts}.png");
        return path;
    }


    private void onBrowseDirectory(object sender, RoutedEventArgs e)
    {
        OpenFolderDialog dlg = new OpenFolderDialog();
        bool? res = dlg.ShowDialog();
        if (res.HasValue && res.Value)
        {
            Folder = dlg.FolderName;
        }
    }



    /// <summary>
    /// Start the server. If permissions are missing, offer to reserve the port and try again
    /// </summary>
    private async Task startServer(int port)
    {
        if (server.Start(port) != HTTPServer.StartResult.AccessDenied) return;

        MessageBoxResult answer = MessageBox.Show(this,
            $"Windows does not allow CamCapture to use port {port} without administrator rights.\n\n" +
            "Allow it permanently for all users of this PC? This is needed only once per port.",
            "CamCapture", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        // avoid changes while the UAC prompt is open
        btnServer.IsEnabled = false;
        tbServer.IsEnabled = false;
        try
        {
            if (await UrlReservation.Request(port) && IsLoaded)
            {
                if (server.Start(port) == HTTPServer.StartResult.Success)
                    sbStatusMessage.Content = "";   // clear the previous permission error
            }
        }
        finally
        {
            btnServer.IsEnabled = true;
        }
    }

    private async void onServerStart(object sender, RoutedEventArgs e)
    {
        if (server.IsConnected)
        {
            server.Stop();
        }
        else
        {
            int port = int.Parse(tbServer.Text);
            Application.Current.Properties["port"] = port;
            await startServer(port);
        }
        tbServer.IsEnabled = !server.IsConnected;
        btnServer.Content = server.IsConnected?SYM_STOP:SYM_START;
        OnPropertyChanged(nameof(IsFolderEditable));
    }

    private void tbServer_TextChanged(object? sender, TextChangedEventArgs? e)
    {
        if (btnServer == null) return;
        try
        {
            int port = int.Parse(tbServer.Text);
            btnServer.IsEnabled = port > 1024 && port <= 65535;
        }
        catch { 
            btnServer.IsEnabled = false;
        }
    }

    private void btnShot_Click(object sender, RoutedEventArgs e)
    {
        if (captureName != null) return;
        captureName = createCaptureName("manual");
    }

    private void cbCams_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        btnPlay.IsEnabled = cbCams.SelectedIndex >= 0;

        if (cbCams.SelectedIndex < 0) return;

        List<IVideoCap> caps = cameraManager.getResolutions(cbCams.SelectedIndex);
        cbResolution.Items.Clear();
        foreach (IVideoCap cap in caps)
        {
            cbResolution.Items.Add( cap );
        }
        cbResolution.SelectedIndex = 0;

    }

    private void btnReload_Click(object sender, RoutedEventArgs e)
    {
        cameraManager.UpdateConfig();
    }

    private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            StopCamera();
            await queue.Close();
            server.Stop();
        }
        catch (Exception)
        {
        }
    }
}