using OpenCvSharp;
using OpenCvSharp.Face;

namespace FaceRecognition.Vision;

/// <summary>
/// Tek bir yuz icin tahmin sonucu tanimlandi.
/// </summary>
public record FacePrediction(string Label, double Distance, double Confidence, bool IsKnown);

/// <summary>
/// LBPH (Local Binary Patterns Histograms) yontemi ile yuz tanima islemleri bu sinifta toplandi.
/// </summary>
public sealed class FaceRecognizerService : IDisposable
{
    public const string UnknownLabel = "Bilinmiyor";

    private readonly object _lock = new();
    private LBPHFaceRecognizer? _recognizer;
    private IReadOnlyList<string> _labelNames = Array.Empty<string>();

    /// <summary>
    /// Bu mesafe degerinin uzerindeki tahminler bilinmeyen kisi olarak kabul edildi.
    /// LBPH yonteminde mesafe ne kadar kucukse benzerlik o kadar yuksektir.
    /// </summary>
    public double DistanceThreshold { get; set; } = 60;

    public bool IsTrained { get; private set; }
    public int LabelCount => _labelNames.Count;
    public int SampleCount { get; private set; }

    /// <summary>
    /// Model, veri kumesindeki orneklerle egitildi.
    /// </summary>
    public void Train(FaceDataset dataset)
    {
        using TrainingData data = dataset.LoadTrainingData();

        if (data.Images.Count == 0)
        {
            throw new InvalidOperationException("Eğitim için hiç örnek bulunamadı. Önce yüz örneği ekleyin.");
        }

        var recognizer = LBPHFaceRecognizer.Create(radius: 1, neighbors: 8, gridX: 8, gridY: 8);
        recognizer.Train(data.Images, data.LabelIds);

        lock (_lock)
        {
            _recognizer?.Dispose();
            _recognizer = recognizer;
            _labelNames = data.LabelNames.ToList();
            SampleCount = data.Images.Count;
            IsTrained = true;
        }
    }

    /// <summary>
    /// Hazirlanmis yuz goruntusu icin etiket tahmini yapildi.
    /// </summary>
    public FacePrediction? Predict(Mat preparedFace)
    {
        lock (_lock)
        {
            if (_recognizer == null || !IsTrained)
            {
                return null;
            }

            _recognizer.Predict(preparedFace, out int labelId, out double distance);

            // Mesafe degeri 0-100 araliginda yaklasik bir guven yuzdesine cevrildi.
            double confidence = Math.Clamp(100 - distance, 0, 100);
            bool known = labelId >= 0 && labelId < _labelNames.Count && distance <= DistanceThreshold;
            string label = known ? _labelNames[labelId] : UnknownLabel;

            return new FacePrediction(label, distance, confidence, known);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _recognizer?.Dispose();
            _recognizer = null;
        }
    }
}
