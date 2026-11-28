using OpenCvSharp;

namespace FaceRecognition.Vision;

/// <summary>
/// Gonullu orneklerden olusan yerel yuz veri kumesi bu sinifta yonetildi.
/// Her etiket icin ayri bir klasor olusturulur: Faces/&lt;etiket&gt;/*.png
/// </summary>
public class FaceDataset
{
    public string RootFolder { get; }

    public FaceDataset(string rootFolder)
    {
        RootFolder = rootFolder;
        Directory.CreateDirectory(RootFolder);
    }

    /// <summary>
    /// Varsayilan veri klasoru kullanicinin yerel uygulama klasorunde olusturuldu.
    /// </summary>
    public static string GetDefaultFolder() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YMH219-FaceRecognition", "Faces");

    /// <summary>
    /// Etiketler ve her etikete ait ornek sayilari listelendi.
    /// </summary>
    public IReadOnlyList<(string Label, int Count)> GetLabelSummary()
    {
        return Directory.GetDirectories(RootFolder)
            .Select(dir => (Label: Path.GetFileName(dir), Count: GetImageFiles(dir).Length))
            .Where(item => item.Count > 0)
            .OrderBy(item => item.Label)
            .ToList();
    }

    /// <summary>
    /// Hazirlanmis yuz goruntusu verilen etiketin klasorune kaydedildi.
    /// </summary>
    public string AddSample(string label, Mat preparedFace)
    {
        string safeLabel = MakeSafeLabel(label);
        if (safeLabel.Length == 0)
        {
            throw new ArgumentException("Etiket adı geçerli karakter içermelidir.", nameof(label));
        }

        string folder = Path.Combine(RootFolder, safeLabel);
        Directory.CreateDirectory(folder);

        string filePath = Path.Combine(folder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
        if (!Cv2.ImWrite(filePath, preparedFace))
        {
            throw new IOException("Örnek görüntü kaydedilemedi: " + filePath);
        }

        return filePath;
    }

    /// <summary>
    /// Verilen etikete ait tum ornekler silindi.
    /// </summary>
    public void DeleteLabel(string label)
    {
        string folder = Path.Combine(RootFolder, label);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Egitim icin tum ornek goruntuler ve sayisal etiket karsiliklari yuklendi.
    /// </summary>
    public TrainingData LoadTrainingData()
    {
        var images = new List<Mat>();
        var labelIds = new List<int>();
        var labelNames = new List<string>();

        foreach ((string label, _) in GetLabelSummary())
        {
            int labelId = labelNames.Count;
            labelNames.Add(label);

            foreach (string file in GetImageFiles(Path.Combine(RootFolder, label)))
            {
                using Mat raw = Cv2.ImRead(file, ImreadModes.Grayscale);
                if (raw.Empty())
                {
                    continue;
                }

                // Farkli boyuttaki dosyalar ayni formata getirildi.
                images.Add(FacePreprocessor.PrepareCropped(raw));
                labelIds.Add(labelId);
            }
        }

        return new TrainingData(images, labelIds, labelNames);
    }

    private static string[] GetImageFiles(string folder) =>
        Directory.GetFiles(folder)
            .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
            .ToArray();

    private static string MakeSafeLabel(string label)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(label.Trim().Where(c => !invalid.Contains(c)).ToArray());
    }
}

/// <summary>
/// Egitim icin yuklenen goruntu ve etiket listeleri bir arada tutuldu.
/// </summary>
public sealed class TrainingData : IDisposable
{
    public IReadOnlyList<Mat> Images { get; }
    public IReadOnlyList<int> LabelIds { get; }
    public IReadOnlyList<string> LabelNames { get; }

    public TrainingData(IReadOnlyList<Mat> images, IReadOnlyList<int> labelIds, IReadOnlyList<string> labelNames)
    {
        Images = images;
        LabelIds = labelIds;
        LabelNames = labelNames;
    }

    public void Dispose()
    {
        foreach (Mat image in Images)
        {
            image.Dispose();
        }
    }
}
