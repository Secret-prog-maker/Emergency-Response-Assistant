using Microsoft.Maui.Graphics;
using Microsoft.Maui.Graphics.Platform;

namespace ERA;

public static class PhotoHelper
{
    public static async Task<byte[]> PrepareAsync(FileResult photo)
    {
        using Stream input = await photo.OpenReadAsync();
        using var ms = new MemoryStream();
        await input.CopyToAsync(ms);
        byte[] original = ms.ToArray();

#if ANDROID
        return await Task.Run(() => ProcessAndroid(original));
#else
        using var image = PlatformImage.FromStream(new MemoryStream(original));
        using var small = image.Downsize(800f, 800f, true);
        return small.AsBytes(ImageFormat.Jpeg, 0.7f);   // no face blur on this platform
#endif
    }

#if ANDROID
    static byte[] ProcessAndroid(byte[] original)
    {
        // 1. Read EXIF rotation
        int orientation;
        using (var exifStream = new MemoryStream(original))
        {
            var exif = new Android.Media.ExifInterface(exifStream);
            orientation = exif.GetAttributeInt(Android.Media.ExifInterface.TagOrientation, 1);
        }

        // 2. Decode at reduced size to avoid out-of-memory
        var bounds = new Android.Graphics.BitmapFactory.Options { InJustDecodeBounds = true };
        Android.Graphics.BitmapFactory.DecodeByteArray(original, 0, original.Length, bounds);
        int sample = 1;
        while (Math.Max(bounds.OutWidth, bounds.OutHeight) / sample > 1600) sample *= 2;

        var opts = new Android.Graphics.BitmapFactory.Options { InSampleSize = sample };
        using var decoded = Android.Graphics.BitmapFactory.DecodeByteArray(original, 0, original.Length, opts);
        if (decoded == null) throw new InvalidOperationException("Could not read the photo.");

        // 3. Rotate upright + scale to max 800px
        var matrix = new Android.Graphics.Matrix();
        switch (orientation)
        {
            case 6: matrix.PostRotate(90); break;
            case 3: matrix.PostRotate(180); break;
            case 8: matrix.PostRotate(270); break;
        }
        float scale = Math.Min(1f, 800f / Math.Max(decoded.Width, decoded.Height));
        matrix.PostScale(scale, scale);

        using var upright = Android.Graphics.Bitmap.CreateBitmap(
            decoded, 0, 0, decoded.Width, decoded.Height, matrix, true)!;

        // 4. Face detection needs RGB_565 with an even width
        int w = upright.Width - (upright.Width % 2);
        int h = upright.Height;
        using var rgb565 = Android.Graphics.Bitmap.CreateBitmap(w, h, Android.Graphics.Bitmap.Config.Rgb565!)!;
        using (var c = new Android.Graphics.Canvas(rgb565))
            c.DrawBitmap(upright, 0, 0, null);

        const int MaxFaces = 10;
        var detector = new Android.Media.FaceDetector(w, h, MaxFaces);
        var faces = new Android.Media.FaceDetector.Face[MaxFaces];
        int found = detector.FindFaces(rgb565, faces);

        using var result = upright.Copy(Android.Graphics.Bitmap.Config.Argb8888!, true)!;
        using var canvas = new Android.Graphics.Canvas(result);

        // 5. Pixelate each confident face
        for (int i = 0; i < found; i++)
        {
            if (faces[i].Confidence() < 0.3f) continue;

            var mid = new Android.Graphics.PointF();
            faces[i].GetMidPoint(mid);
            float r = faces[i].EyesDistance() * 2.0f;

            int left = Math.Max(0, (int)(mid.X - r));
            int top = Math.Max(0, (int)(mid.Y - r));
            int right = Math.Min(result.Width, (int)(mid.X + r));
            int bottom = Math.Min(result.Height, (int)(mid.Y + r));
            int fw = right - left, fh = bottom - top;
            if (fw < 8 || fh < 8) continue;

            using var region = Android.Graphics.Bitmap.CreateBitmap(result, left, top, fw, fh);
            using var tiny = Android.Graphics.Bitmap.CreateScaledBitmap(region, Math.Max(1, fw / 14), Math.Max(1, fh / 14), true)!;
            using var blocky = Android.Graphics.Bitmap.CreateScaledBitmap(tiny, fw, fh, false)!;
            canvas.DrawBitmap(blocky, left, top, null);
        }

        using var output = new MemoryStream();
        result.Compress(Android.Graphics.Bitmap.CompressFormat.Jpeg!, 70, output);
        return output.ToArray();
    }
#endif
}