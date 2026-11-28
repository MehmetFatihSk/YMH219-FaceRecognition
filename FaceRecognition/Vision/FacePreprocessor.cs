using OpenCvSharp;
using Size = OpenCvSharp.Size;

namespace FaceRecognition.Vision;

/// <summary>
/// Tanima oncesi yuz goruntulerinin ayni formata getirilmesi icin yardimci sinif olusturuldu.
/// </summary>
public static class FacePreprocessor
{
    public static readonly Size FaceSize = new(120, 120);

    /// <summary>
    /// Yuz bolgesi kesildi, griye cevrildi, sabit boyuta getirildi ve histogrami esitlendi.
    /// </summary>
    public static Mat Prepare(Mat image, Rect faceRect)
    {
        Rect safeRect = faceRect.Intersect(new Rect(0, 0, image.Width, image.Height));
        using var face = new Mat(image, safeRect);
        return PrepareCropped(face);
    }

    /// <summary>
    /// Onceden kesilmis yuz goruntusu tanima formatina getirildi.
    /// </summary>
    public static Mat PrepareCropped(Mat face)
    {
        var gray = new Mat();
        if (face.Channels() == 1)
        {
            face.CopyTo(gray);
        }
        else
        {
            Cv2.CvtColor(face, gray, ColorConversionCodes.BGR2GRAY);
        }

        Cv2.Resize(gray, gray, FaceSize);
        Cv2.EqualizeHist(gray, gray);
        return gray;
    }
}
