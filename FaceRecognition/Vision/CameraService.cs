using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Kameradan surekli kare okuma islemi arka plan gorevinde yapildi.
/// </summary>
public sealed class CameraService : IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public bool IsRunning { get; private set; }

    /// <summary>
    /// Yeni bir kare okundugunda tetiklenir. Olay arka plan is parcaciginda calisir.
    /// </summary>
    public event EventHandler<Mat>? FrameCaptured;

    /// <summary>
    /// Kamera okuma sirasinda hata olustugunda tetiklenir.
    /// </summary>
    public event EventHandler<string>? ErrorOccurred;

    /// <summary>
    /// Kamera acildi ve kare okuma dongusu baslatildi.
    /// </summary>
    public void Start(int cameraIndex = 0)
    {
        if (IsRunning)
        {
            return;
        }

        _capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
        if (!_capture.IsOpened())
        {
            _capture.Dispose();
            _capture = null;
            throw new InvalidOperationException(
                "Kamera açılamadı. Kameranın bağlı olduğundan, başka bir uygulama tarafından kullanılmadığından " +
                "ve Windows gizlilik ayarlarında kamera erişimine izin verildiğinden emin olun.");
        }

        _capture.Set(VideoCaptureProperties.FrameWidth, 640);
        _capture.Set(VideoCaptureProperties.FrameHeight, 480);

        _cts = new CancellationTokenSource();
        IsRunning = true;
        _loopTask = Task.Run(() => CaptureLoop(_capture, _cts.Token));
    }

    /// <summary>
    /// Kare okuma dongusu durduruldu ve kamera serbest birakildi.
    /// </summary>
    public void Stop()
    {
        if (!IsRunning)
        {
            return;
        }

        IsRunning = false;
        _cts?.Cancel();

        try
        {
            _loopTask?.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Dongu icindeki hatalar ErrorOccurred olayi ile bildirildigi icin burada gormezden gelindi.
        }

        _capture?.Release();
        _capture?.Dispose();
        _capture = null;
        _cts?.Dispose();
        _cts = null;
    }

    private void CaptureLoop(VideoCapture capture, CancellationToken token)
    {
        int emptyFrameCount = 0;

        while (!token.IsCancellationRequested)
        {
            using var frame = new Mat();
            if (!capture.Read(frame) || frame.Empty())
            {
                // Arka arkaya bos kare gelmesi kamera baglantisinin koptugu seklinde yorumlandi.
                emptyFrameCount++;
                if (emptyFrameCount > 50)
                {
                    ErrorOccurred?.Invoke(this, "Kameradan görüntü alınamıyor. Kamera bağlantısı kopmuş olabilir.");
                    break;
                }
                Thread.Sleep(20);
                continue;
            }

            emptyFrameCount = 0;
            FrameCaptured?.Invoke(this, frame);
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
