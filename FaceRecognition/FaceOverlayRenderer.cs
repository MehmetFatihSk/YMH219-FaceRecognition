using FaceRecognition.Vision;
using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace FaceRecognition;

/// <summary>
/// Analiz sonuclarinin goruntu uzerine cizilmesi bu sinifa ayrildi.
/// Turkce karakterlerin dogru gorunmesi icin yazilar GDI+ ile cizildi.
/// </summary>
public static class FaceOverlayRenderer
{
    private static readonly Font LabelFont = new("Segoe UI", 11, FontStyle.Bold);

    /// <summary>
    /// Mat goruntusu Bitmap nesnesine cevrildi ve yuz cerceveleri eklendi.
    /// </summary>
    public static Bitmap Render(Mat image, IReadOnlyList<FaceResult> results)
    {
        Bitmap bitmap = BitmapConverter.ToBitmap(image);

        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        float penWidth = Math.Max(2, image.Width / 250f);

        for (int i = 0; i < results.Count; i++)
        {
            FaceResult result = results[i];
            Color color = GetColor(result.Prediction);
            var rect = new Rectangle(result.Bounds.X, result.Bounds.Y, result.Bounds.Width, result.Bounds.Height);

            using var pen = new Pen(color, penWidth);
            g.DrawRectangle(pen, rect);

            string text = BuildLabel(i + 1, result.Prediction);
            SizeF size = g.MeasureString(text, LabelFont);
            float textY = rect.Y - size.Height - 2;
            if (textY < 0)
            {
                textY = rect.Bottom + 2;
            }

            using var background = new SolidBrush(Color.FromArgb(200, color));
            g.FillRectangle(background, rect.X, textY, size.Width + 6, size.Height);
            g.DrawString(text, LabelFont, Brushes.White, rect.X + 3, textY);
        }

        return bitmap;
    }

    /// <summary>
    /// Yuz icin gosterilecek etiket metni olusturuldu.
    /// </summary>
    public static string BuildLabel(int index, FacePrediction? prediction)
    {
        if (prediction == null)
        {
            return $"#{index} Yüz";
        }

        return prediction.IsKnown
            ? $"#{index} {prediction.Label} (%{prediction.Confidence:0})"
            : $"#{index} {prediction.Label}";
    }

    private static Color GetColor(FacePrediction? prediction)
    {
        if (prediction == null)
        {
            return Color.DodgerBlue;
        }

        return prediction.IsKnown ? Color.LimeGreen : Color.OrangeRed;
    }
}
