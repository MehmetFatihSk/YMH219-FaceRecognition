using OpenCvSharp;
using Size = OpenCvSharp.Size;

namespace FaceRecognition.Vision;

/// <summary>
/// Haar Cascade siniflandiricisi ile goruntudeki yuz bolgelerinin bulunmasi bu sinifta toplandi.
/// </summary>
public sealed class FaceDetector : IDisposable
{
    public const string DefaultModelFile = "haarcascade_frontalface_default.xml";

    private readonly CascadeClassifier _classifier;

    public string ModelPath { get; }

    /// <summary>
    /// Model dosyasi yuklendi; dosya yoksa veya bozuksa anlasilir hata firlatildi.
    /// </summary>
    public FaceDetector(string modelPath)
    {
        ModelPath = modelPath;

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException(
                $"Yüz algılama model dosyası bulunamadı:\n{modelPath}\n\n" +
                $"'{DefaultModelFile}' dosyasının uygulama klasöründeki 'Models' klasöründe olduğundan emin olun.",
                modelPath);
        }

        _classifier = new CascadeClassifier(modelPath);
        if (_classifier.Empty())
        {
            _classifier.Dispose();
            throw new InvalidDataException($"Model dosyası okunamadı veya geçersiz:\n{modelPath}");
        }
    }

    /// <summary>
    /// Uygulama klasorundeki varsayilan model yolu olusturuldu.
    /// </summary>
    public static string GetDefaultModelPath() =>
        Path.Combine(AppContext.BaseDirectory, "Models", DefaultModelFile);

    /// <summary>
    /// Goruntudeki tum yuzler bulundu ve buyukten kucuge siralandi.
    /// </summary>
    public Rect[] Detect(Mat image)
    {
        using var gray = new Mat();
        if (image.Channels() == 1)
        {
            image.CopyTo(gray);
        }
        else
        {
            Cv2.CvtColor(image, gray, ColorConversionCodes.BGR2GRAY);
        }

        // Isik farkliliklarinin etkisini azaltmak icin histogram esitlendi.
        Cv2.EqualizeHist(gray, gray);

        int minSize = Math.Max(40, Math.Min(image.Width, image.Height) / 10);
        Rect[] faces = _classifier.DetectMultiScale(
            gray,
            scaleFactor: 1.1,
            minNeighbors: 5,
            flags: HaarDetectionTypes.ScaleImage,
            minSize: new Size(minSize, minSize));

        return faces.OrderByDescending(f => f.Width * f.Height).ToArray();
    }

    public void Dispose()
    {
        _classifier.Dispose();
    }
}
