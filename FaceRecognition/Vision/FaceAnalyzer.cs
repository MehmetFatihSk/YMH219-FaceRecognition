using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Goruntude bulunan tek bir yuzun konumu ve tahmin sonucu tanimlandi.
/// </summary>
public record FaceResult(Rect Bounds, FacePrediction? Prediction);

/// <summary>
/// Yuz algilama ve yuz tanima adimlari tek bir analiz isleminde birlestirildi.
/// </summary>
public class FaceAnalyzer
{
    private readonly object _lock = new();
    private readonly FaceDetector _detector;
    private readonly FaceRecognizerService _recognizer;

    public FaceAnalyzer(FaceDetector detector, FaceRecognizerService recognizer)
    {
        _detector = detector;
        _recognizer = recognizer;
    }

    /// <summary>
    /// Goruntudeki tum yuzler bulundu; model egitildiyse her yuz icin tahmin yapildi.
    /// </summary>
    public IReadOnlyList<FaceResult> Analyze(Mat image)
    {
        lock (_lock)
        {
            var results = new List<FaceResult>();

            foreach (Rect face in _detector.Detect(image))
            {
                FacePrediction? prediction = null;
                if (_recognizer.IsTrained)
                {
                    using Mat prepared = FacePreprocessor.Prepare(image, face);
                    prediction = _recognizer.Predict(prepared);
                }

                results.Add(new FaceResult(face, prediction));
            }

            return results;
        }
    }

    /// <summary>
    /// Goruntudeki en buyuk yuz bulunup tanima formatina getirildi; yuz yoksa null donduruldu.
    /// </summary>
    public Mat? ExtractLargestFace(Mat image)
    {
        lock (_lock)
        {
            Rect[] faces = _detector.Detect(image);
            return faces.Length == 0 ? null : FacePreprocessor.Prepare(image, faces[0]);
        }
    }
}
