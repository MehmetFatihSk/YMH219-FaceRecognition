using System.Diagnostics;
using FaceRecognition.Vision;
using OpenCvSharp;

namespace FaceRecognition;

/// <summary>
/// Yuz algilama ve tanima uygulamasinin ana penceresi olusturuldu.
/// </summary>
public class MainForm : Form
{
    // Kamera modunda yuz kaydetme ve sonuc listesi yenileme araliklari tanimlandi.
    private static readonly TimeSpan AutoSaveInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ResultRefreshInterval = TimeSpan.FromMilliseconds(400);

    private readonly CameraService _camera = new();
    private readonly FaceRecognizerService _recognizer = new();
    private readonly FaceDataset _dataset = new(FaceDataset.GetDefaultFolder());
    private readonly string _captureFolder;
    private FaceDetector? _detector;
    private FaceAnalyzer? _analyzer;

    /// <summary>
    /// Ornek ekleme icin en son goruntulenen kare saklandi.
    /// </summary>
    private Mat? _lastFrame;
    private IReadOnlyList<FaceResult> _lastResults = Array.Empty<FaceResult>();
    private readonly object _frameLock = new();
    private DateTime _lastAutoSave = DateTime.MinValue;
    private DateTime _lastResultUpdate = DateTime.MinValue;

    // Goruntu alani ve kaynak kontrolleri
    private readonly PictureBox _pictureBox = new();
    private readonly Button _startCameraButton = new();
    private readonly Button _stopCameraButton = new();
    private readonly Button _selectImageButton = new();
    private readonly NumericUpDown _cameraIndexInput = new();
    private readonly CheckBox _saveFacesCheck = new();
    private readonly Button _openCapturesButton = new();

    // Sonuc kontrolleri
    private readonly ListView _resultList = new();

    // Egitim kontrolleri
    private readonly TextBox _labelBox = new();
    private readonly Button _addSampleButton = new();
    private readonly Button _trainButton = new();
    private readonly Button _deleteLabelButton = new();
    private readonly Button _openDatasetButton = new();
    private readonly ListView _labelList = new();
    private readonly NumericUpDown _thresholdInput = new();
    private readonly Label _modelStatusLabel = new();

    private readonly StatusStrip _statusStrip = new();
    private readonly ToolStripStatusLabel _statusLabel = new();

    public MainForm()
    {
        _captureFolder = Path.Combine(Path.GetDirectoryName(_dataset.RootFolder)!, "Captures");

        BuildLayout();
        RegisterEvents();
        Shown += (_, _) => InitializeVision();
    }

    #region Arayuz olusturma

    /// <summary>
    /// Form uzerindeki kontroller olusturuldu ve yerlestirildi.
    /// </summary>
    private void BuildLayout()
    {
        Text = "YMH219 - OpenCV ile Yüz Algılama ve Tanıma";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new System.Drawing.Size(1200, 760);
        MinimumSize = new System.Drawing.Size(1000, 650);
        Font = new Font("Segoe UI", 9.5f);

        var sourcePanel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 0), WrapContents = false };
        _cameraIndexInput.Minimum = 0;
        _cameraIndexInput.Maximum = 9;
        _cameraIndexInput.Width = 50;
        _cameraIndexInput.Margin = new Padding(0, 5, 10, 0);
        ConfigureButton(_startCameraButton, "Kamerayı Başlat");
        ConfigureButton(_stopCameraButton, "Kamerayı Durdur");
        ConfigureButton(_selectImageButton, "Görüntü Seç...");
        _saveFacesCheck.Text = "Algılanan yüzleri klasöre kaydet";
        _saveFacesCheck.AutoSize = true;
        _saveFacesCheck.Margin = new Padding(16, 7, 6, 0);
        ConfigureButton(_openCapturesButton, "Kayıt Klasörü");
        sourcePanel.Controls.AddRange(new Control[]
        {
            new Label { Text = "Kamera no:", AutoSize = true, Margin = new Padding(0, 8, 4, 0) },
            _cameraIndexInput, _startCameraButton, _stopCameraButton, _selectImageButton,
            _saveFacesCheck, _openCapturesButton
        });

        _pictureBox.Dock = DockStyle.Fill;
        _pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
        _pictureBox.BackColor = Color.FromArgb(30, 30, 30);
        _pictureBox.Paint += PictureBox_Paint;

        var imageGroup = new GroupBox { Text = "Görüntü", Dock = DockStyle.Fill, Padding = new Padding(8) };
        imageGroup.Controls.Add(_pictureBox);

        var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8) };
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 360));
        main.Controls.Add(imageGroup, 0, 0);
        main.Controls.Add(BuildSidePanel(), 1, 0);

        _statusLabel.Spring = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _statusStrip.Items.Add(_statusLabel);

        Controls.Add(main);
        Controls.Add(sourcePanel);
        Controls.Add(_statusStrip);
    }

    private Control BuildSidePanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 58));

        // Algilama sonuclari bolumu
        var resultGroup = new GroupBox { Text = "Algılama / Tanıma Sonuçları", Dock = DockStyle.Fill, Padding = new Padding(8) };
        _resultList.Dock = DockStyle.Fill;
        _resultList.View = View.Details;
        _resultList.FullRowSelect = true;
        _resultList.GridLines = true;
        _resultList.Columns.Add("#", 35);
        _resultList.Columns.Add("Etiket", 100);
        _resultList.Columns.Add("Güven", 60, HorizontalAlignment.Right);
        _resultList.Columns.Add("Mesafe", 60, HorizontalAlignment.Right);
        _resultList.Columns.Add("Boyut", 62);
        resultGroup.Controls.Add(_resultList);

        // Egitim bolumu
        var trainGroup = new GroupBox { Text = "Örnek Ekleme ve Eğitim", Dock = DockStyle.Fill, Padding = new Padding(8) };
        var trainTop = new TableLayoutPanel { Dock = DockStyle.Top, Height = 150, ColumnCount = 2, RowCount = 4 };
        trainTop.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        trainTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 4; i++)
        {
            trainTop.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        }

        _labelBox.Dock = DockStyle.Fill;
        _labelBox.PlaceholderText = "ör. Ali, Ayse";
        _labelBox.MaxLength = 30;
        _labelBox.AccessibleName = "Etiket";
        ConfigureButton(_addSampleButton, "Seçili Yüzü Örnek Olarak Ekle");
        new ToolTip().SetToolTip(_addSampleButton,
            "Sonuç listesinden bir yüz seçilirse o yüz, seçilmezse görüntüdeki en büyük yüz eklenir.");
        _addSampleButton.Dock = DockStyle.Fill;
        ConfigureButton(_trainButton, "Modeli Eğit");
        _trainButton.Dock = DockStyle.Fill;
        _thresholdInput.Minimum = 20;
        _thresholdInput.Maximum = 200;
        _thresholdInput.Value = (decimal)_recognizer.DistanceThreshold;
        _thresholdInput.Width = 70;

        trainTop.Controls.Add(CreateCaption("Etiket (kişi):"), 0, 0);
        trainTop.Controls.Add(_labelBox, 1, 0);
        trainTop.Controls.Add(_addSampleButton, 0, 1);
        trainTop.SetColumnSpan(_addSampleButton, 2);
        trainTop.Controls.Add(CreateCaption("Eşik (mesafe):"), 0, 2);
        trainTop.Controls.Add(_thresholdInput, 1, 2);
        trainTop.Controls.Add(_trainButton, 0, 3);
        trainTop.SetColumnSpan(_trainButton, 2);

        _modelStatusLabel.Dock = DockStyle.Top;
        _modelStatusLabel.Height = 26;
        _modelStatusLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        _modelStatusLabel.TextAlign = ContentAlignment.MiddleLeft;

        _labelList.Dock = DockStyle.Fill;
        _labelList.View = View.Details;
        _labelList.FullRowSelect = true;
        _labelList.GridLines = true;
        _labelList.MultiSelect = false;
        _labelList.Columns.Add("Etiket", 180);
        _labelList.Columns.Add("Örnek Sayısı", 100, HorizontalAlignment.Right);

        var labelButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, WrapContents = false };
        ConfigureButton(_deleteLabelButton, "Seçili Etiketi Sil");
        ConfigureButton(_openDatasetButton, "Veri Klasörünü Aç");
        labelButtons.Controls.Add(_deleteLabelButton);
        labelButtons.Controls.Add(_openDatasetButton);

        trainGroup.Controls.Add(_labelList);
        trainGroup.Controls.Add(labelButtons);
        trainGroup.Controls.Add(_modelStatusLabel);
        trainGroup.Controls.Add(trainTop);

        panel.Controls.Add(resultGroup, 0, 0);
        panel.Controls.Add(trainGroup, 0, 1);
        return panel;
    }

    private static Label CreateCaption(string text) =>
        new() { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

    private static void ConfigureButton(Button button, string text)
    {
        button.Text = text;
        button.AutoSize = true;
        button.Height = 30;
        button.Margin = new Padding(0, 2, 6, 2);
    }

    #endregion

    /// <summary>
    /// Olay baglantilari tek bir yerde yapildi.
    /// </summary>
    private void RegisterEvents()
    {
        _startCameraButton.Click += (_, _) => StartCamera();
        _stopCameraButton.Click += (_, _) => StopCamera();
        _selectImageButton.Click += (_, _) => SelectImage();
        _addSampleButton.Click += (_, _) => AddSample();
        _trainButton.Click += (_, _) => TrainModel(showMessage: true);
        _deleteLabelButton.Click += (_, _) => DeleteSelectedLabel();
        _openDatasetButton.Click += (_, _) => OpenFolder(_dataset.RootFolder);
        _openCapturesButton.Click += (_, _) => OpenFolder(_captureFolder);
        _thresholdInput.ValueChanged += (_, _) => _recognizer.DistanceThreshold = (double)_thresholdInput.Value;
        _labelList.SelectedIndexChanged += (_, _) =>
        {
            if (_labelList.SelectedItems.Count > 0)
            {
                _labelBox.Text = _labelList.SelectedItems[0].Text;
            }
            UpdateControls();
        };

        _camera.FrameCaptured += Camera_FrameCaptured;
        _camera.ErrorOccurred += (_, message) => RunOnUi(() =>
        {
            StopCamera();
            ShowError(message);
        });

        FormClosing += (_, _) =>
        {
            _camera.Dispose();
            _recognizer.Dispose();
            _detector?.Dispose();
            lock (_frameLock)
            {
                _lastFrame?.Dispose();
            }
        };
    }

    /// <summary>
    /// Model dosyasi yuklendi ve mevcut ornekler varsa model egitildi.
    /// </summary>
    private void InitializeVision()
    {
        try
        {
            _detector = new FaceDetector(FaceDetector.GetDefaultModelPath());
            _analyzer = new FaceAnalyzer(_detector, _recognizer);
            _statusLabel.Text = "Yüz algılama modeli yüklendi. Kamera başlatılabilir veya görüntü seçilebilir.";
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException or OpenCVException)
        {
            // Model dosyasi bulunamadiginda uygulama kapatilmadan kullanici bilgilendirildi.
            _statusLabel.Text = "Yüz algılama modeli yüklenemedi.";
            ShowError(ex.Message);
        }
        catch (Exception ex) when (ex is DllNotFoundException or TypeInitializationException or BadImageFormatException)
        {
            _statusLabel.Text = "OpenCV kütüphanesi yüklenemedi.";
            ShowError("OpenCV yerel kütüphanesi yüklenemedi. Projenin x64 olarak derlendiğinden ve " +
                      "Visual C++ çalışma zamanının kurulu olduğundan emin olun.\n\n" + ex.Message);
        }

        RefreshLabelList();
        if (_analyzer != null && _dataset.GetLabelSummary().Count > 0)
        {
            TrainModel(showMessage: false);
        }

        UpdateControls();
    }

    #region Kamera ve goruntu islemleri

    private void StartCamera()
    {
        if (_analyzer == null)
        {
            ShowError("Yüz algılama modeli yüklenmediği için kamera başlatılamıyor.");
            return;
        }

        try
        {
            _camera.Start((int)_cameraIndexInput.Value);
            _statusLabel.Text = "Kamera çalışıyor.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or OpenCVException)
        {
            _statusLabel.Text = "Kamera başlatılamadı.";
            ShowError(ex.Message);
        }

        UpdateControls();
    }

    private void StopCamera()
    {
        _camera.Stop();
        _statusLabel.Text = "Kamera durduruldu.";
        UpdateControls();
    }

    /// <summary>
    /// Kameradan gelen kare arka planda analiz edildi ve sonuc arayuze aktarildi.
    /// </summary>
    private void Camera_FrameCaptured(object? sender, Mat frame)
    {
        if (_analyzer == null || IsDisposed)
        {
            return;
        }

        // Ayna etkisi icin goruntu yatay cevrildi.
        using var mirrored = new Mat();
        Cv2.Flip(frame, mirrored, FlipMode.Y);

        IReadOnlyList<FaceResult> results = _analyzer.Analyze(mirrored);
        Bitmap bitmap = FaceOverlayRenderer.Render(mirrored, results);

        lock (_frameLock)
        {
            _lastFrame?.Dispose();
            _lastFrame = mirrored.Clone();
            _lastResults = results;
        }

        if (_saveFacesCheck.Checked && results.Count > 0 && DateTime.Now - _lastAutoSave > AutoSaveInterval)
        {
            _lastAutoSave = DateTime.Now;
            SaveDetectedFaces(mirrored, results);
        }

        // Sonuc listesinin cok sik yenilenmesi engellendi.
        bool updateList = DateTime.Now - _lastResultUpdate > ResultRefreshInterval;
        if (updateList)
        {
            _lastResultUpdate = DateTime.Now;
        }

        RunOnUi(() =>
        {
            ShowImage(bitmap);
            if (updateList)
            {
                ShowResults(results);
            }
        });
    }

    private void SelectImage()
    {
        if (_analyzer == null)
        {
            ShowError("Yüz algılama modeli yüklenmediği için görüntü işlenemiyor.");
            return;
        }

        using var dialog = new OpenFileDialog
        {
            Title = "Görüntü Seç",
            Filter = "Görüntü dosyaları (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
        };

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        StopCamera();
        ProcessImageFile(dialog.FileName);
    }

    /// <summary>
    /// Secilen goruntu dosyasi okundu ve analiz edildi.
    /// </summary>
    private void ProcessImageFile(string filePath)
    {
        if (_analyzer == null)
        {
            return;
        }

        try
        {
            // Turkce karakter iceren yollarda sorun yasanmamasi icin dosya bellekten cozuldu.
            byte[] bytes = File.ReadAllBytes(filePath);
            using Mat image = Cv2.ImDecode(bytes, ImreadModes.Color);
            if (image.Empty())
            {
                ShowError("Görüntü dosyası okunamadı veya desteklenmeyen bir biçimde.");
                return;
            }

            IReadOnlyList<FaceResult> results = _analyzer.Analyze(image);
            ShowImage(FaceOverlayRenderer.Render(image, results));
            ShowResults(results);

            lock (_frameLock)
            {
                _lastFrame?.Dispose();
                _lastFrame = image.Clone();
                _lastResults = results;
            }

            if (_saveFacesCheck.Checked && results.Count > 0)
            {
                SaveDetectedFaces(image, results);
            }

            _statusLabel.Text = $"{Path.GetFileName(filePath)}: {results.Count} yüz algılandı.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            ShowError("Görüntü işlenemedi:\n" + ex.Message);
        }

        UpdateControls();
    }

    /// <summary>
    /// Algilanan yuzler ayri goruntu dosyalari olarak kayit klasorune yazildi.
    /// </summary>
    private void SaveDetectedFaces(Mat image, IReadOnlyList<FaceResult> results)
    {
        try
        {
            Directory.CreateDirectory(_captureFolder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            for (int i = 0; i < results.Count; i++)
            {
                Rect bounds = results[i].Bounds.Intersect(new Rect(0, 0, image.Width, image.Height));
                using var face = new Mat(image, bounds);
                string label = results[i].Prediction?.Label ?? "yuz";
                Cv2.ImWrite(Path.Combine(_captureFolder, $"{stamp}-{i + 1}-{label}.png"), face);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OpenCVException)
        {
            RunOnUi(() => _statusLabel.Text = "Yüz görüntüleri kaydedilemedi: " + ex.Message);
        }
    }

    #endregion

    #region Egitim islemleri

    /// <summary>
    /// Sonuc listesinde secilen yuz, secim yoksa en buyuk yuz girilen etiket ile veri kumesine eklendi.
    /// </summary>
    private void AddSample()
    {
        string label = _labelBox.Text.Trim();
        if (label.Length == 0)
        {
            MessageBox.Show(this, "Önce bir etiket (kişi adı) girin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (_analyzer == null)
        {
            return;
        }

        Mat? frame;
        IReadOnlyList<FaceResult> lastResults;
        lock (_frameLock)
        {
            frame = _lastFrame?.Clone();
            lastResults = _lastResults;
        }

        int selectedIndex = _resultList.SelectedIndices.Count > 0 ? _resultList.SelectedIndices[0] : -1;

        if (frame == null)
        {
            MessageBox.Show(this, "Önce kamerayı başlatın veya bir görüntü seçin.", "Uyarı",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using (frame)
        {
            // Listeden yuz secildiyse o yuz, secilmediyse goruntudeki en buyuk yuz kullanildi.
            using Mat? face = selectedIndex >= 0 && selectedIndex < lastResults.Count
                ? FacePreprocessor.Prepare(frame, lastResults[selectedIndex].Bounds)
                : _analyzer.ExtractLargestFace(frame);
            if (face == null)
            {
                MessageBox.Show(this, "Görüntüde yüz algılanamadı. Yüzün kameraya dönük ve iyi aydınlatılmış olduğundan emin olun.",
                    "Yüz Bulunamadı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                _dataset.AddSample(label, face);
                RefreshLabelList();
                _statusLabel.Text = $"\"{label}\" etiketi için örnek eklendi. Örnek ekledikten sonra modeli yeniden eğitin.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                ShowError("Örnek kaydedilemedi:\n" + ex.Message);
            }
        }
    }

    /// <summary>
    /// Son goruntu guncel model ile yeniden analiz edildi ve ekrana yansitildi.
    /// </summary>
    private void ReanalyzeLastFrame()
    {
        if (_analyzer == null)
        {
            return;
        }

        lock (_frameLock)
        {
            if (_lastFrame == null)
            {
                return;
            }

            IReadOnlyList<FaceResult> results = _analyzer.Analyze(_lastFrame);
            _lastResults = results;
            ShowImage(FaceOverlayRenderer.Render(_lastFrame, results));
            ShowResults(results);
        }
    }

    private void TrainModel(bool showMessage)
    {
        IReadOnlyList<(string Label, int Count)> summary = _dataset.GetLabelSummary();
        if (summary.Count == 0)
        {
            if (showMessage)
            {
                MessageBox.Show(this, "Eğitim için önce en az bir etikete yüz örneği ekleyin.", "Bilgi",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return;
        }

        try
        {
            Cursor = Cursors.WaitCursor;
            _recognizer.Train(_dataset);
            _statusLabel.Text = $"Model eğitildi: {_recognizer.LabelCount} etiket, {_recognizer.SampleCount} örnek.";

            // Kamera kapaliyken ekrandaki goruntu yeni model ile tekrar analiz edildi.
            if (!_camera.IsRunning)
            {
                ReanalyzeLastFrame();
            }

            if (showMessage && summary.Count < 2)
            {
                MessageBox.Show(this,
                    "Model tek etiket ile eğitildi. Anlamlı bir tanıma gösterimi için en az iki farklı kişi/etiket eklenmesi önerilir.",
                    "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or OpenCVException)
        {
            ShowError("Model eğitilemedi:\n" + ex.Message);
        }
        finally
        {
            Cursor = Cursors.Default;
            UpdateControls();
        }
    }

    private void DeleteSelectedLabel()
    {
        if (_labelList.SelectedItems.Count == 0)
        {
            return;
        }

        string label = _labelList.SelectedItems[0].Text;
        DialogResult answer = MessageBox.Show(this,
            $"\"{label}\" etiketine ait tüm örnekler silinecek. Devam edilsin mi?",
            "Etiketi Sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

        if (answer != DialogResult.Yes)
        {
            return;
        }

        try
        {
            _dataset.DeleteLabel(label);
            RefreshLabelList();
            _statusLabel.Text = $"\"{label}\" etiketi silindi. Modeli yeniden eğitin.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Etiket silinemedi:\n" + ex.Message);
        }
    }

    #endregion

    #region Arayuz guncelleme

    private void ShowImage(Bitmap bitmap)
    {
        Image? old = _pictureBox.Image;
        _pictureBox.Image = bitmap;
        old?.Dispose();
    }

    private void ShowResults(IReadOnlyList<FaceResult> results)
    {
        _resultList.BeginUpdate();
        _resultList.Items.Clear();
        for (int i = 0; i < results.Count; i++)
        {
            FacePrediction? prediction = results[i].Prediction;
            var item = new ListViewItem((i + 1).ToString());
            item.SubItems.Add(prediction?.Label ?? "(model yok)");
            item.SubItems.Add(prediction == null ? "-" : $"%{prediction.Confidence:0}");
            item.SubItems.Add(prediction == null ? "-" : prediction.Distance.ToString("0.0"));
            item.SubItems.Add($"{results[i].Bounds.Width}x{results[i].Bounds.Height}");
            item.ForeColor = prediction == null ? Color.DodgerBlue : prediction.IsKnown ? Color.ForestGreen : Color.OrangeRed;
            _resultList.Items.Add(item);
        }
        _resultList.EndUpdate();
    }

    private void RefreshLabelList()
    {
        _labelList.BeginUpdate();
        _labelList.Items.Clear();
        try
        {
            foreach ((string label, int count) in _dataset.GetLabelSummary())
            {
                var item = new ListViewItem(label);
                item.SubItems.Add(count.ToString());
                _labelList.Items.Add(item);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _statusLabel.Text = "Veri klasörü okunamadı: " + ex.Message;
        }
        _labelList.EndUpdate();
        UpdateControls();
    }

    /// <summary>
    /// Buton durumlari ve model durum metni guncellendi.
    /// </summary>
    private void UpdateControls()
    {
        bool ready = _analyzer != null;
        bool running = _camera.IsRunning;

        _startCameraButton.Enabled = ready && !running;
        _stopCameraButton.Enabled = running;
        _selectImageButton.Enabled = ready;
        _cameraIndexInput.Enabled = !running;
        _addSampleButton.Enabled = ready;
        _trainButton.Enabled = ready && _labelList.Items.Count > 0;
        _deleteLabelButton.Enabled = _labelList.SelectedItems.Count > 0;

        if (!ready)
        {
            _modelStatusLabel.Text = "Model durumu: Algılama modeli yüklenemedi";
            _modelStatusLabel.ForeColor = Color.Firebrick;
        }
        else if (_recognizer.IsTrained)
        {
            _modelStatusLabel.Text = $"Model durumu: Eğitildi ({_recognizer.LabelCount} etiket, {_recognizer.SampleCount} örnek)";
            _modelStatusLabel.ForeColor = Color.ForestGreen;
        }
        else
        {
            _modelStatusLabel.Text = "Model durumu: Eğitilmedi (yalnızca algılama)";
            _modelStatusLabel.ForeColor = Color.DarkOrange;
        }
    }

    /// <summary>
    /// Goruntu yokken PictureBox uzerine yonlendirici bir metin cizildi.
    /// </summary>
    private void PictureBox_Paint(object? sender, PaintEventArgs e)
    {
        if (_pictureBox.Image != null)
        {
            return;
        }

        const string text = "Kamerayı başlatın veya bir görüntü seçin.";
        using var font = new Font("Segoe UI", 13);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString(text, font, Brushes.Gainsboro, _pictureBox.ClientRectangle, format);
    }

    private static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed || Disposing)
        {
            return;
        }

        if (InvokeRequired)
        {
            try
            {
                BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // Form kapanirken gelen cagrilar gormezden gelindi.
            }
        }
        else
        {
            action();
        }
    }

    private void ShowError(string message)
    {
        MessageBox.Show(this, message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    #endregion
}
