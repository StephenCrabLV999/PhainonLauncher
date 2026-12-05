using System;
using System.Numerics;
using System.Threading.Tasks;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;

namespace Phainon
{
    internal static partial class Motion
    {
        internal static Visual Visual(FrameworkElement element)
        {
            ElementCompositionPreview.SetIsTranslationEnabled(element, true);
            return ElementCompositionPreview.GetElementVisual(element);
        }
        internal static void Place(Visual visual, Vector3 translation) => visual.Properties.InsertVector3("Translation", translation);
        internal static int Duration(int requested)
        {
            try { if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return 0; }
            catch { }
            return Math.Max(0, requested);
        }
        internal static CubicBezierEasingFunction Ease(Compositor compositor) =>
            compositor.CreateCubicBezierEasingFunction(new Vector2(.16f, 1), new Vector2(.30f, 1));
        internal static ScalarKeyFrameAnimation Scalar(Compositor compositor, float target, int duration, float? start = null, int delay = 0)
        {
            var animation = compositor.CreateScalarKeyFrameAnimation();
            if (start.HasValue) animation.InsertKeyFrame(0, start.Value); else animation.InsertExpressionKeyFrame(0, "this.StartingValue");
            animation.InsertKeyFrame(1, target, Ease(compositor));
            animation.Duration = TimeSpan.FromMilliseconds(Math.Max(1, duration)); animation.DelayTime = TimeSpan.FromMilliseconds(delay);
            return animation;
        }
        internal static Vector3KeyFrameAnimation Vector(Compositor compositor, Vector3 target, int duration, Vector3? start = null)
        {
            var animation = compositor.CreateVector3KeyFrameAnimation();
            if (start.HasValue) animation.InsertKeyFrame(0, start.Value); else animation.InsertExpressionKeyFrame(0, "this.StartingValue");
            animation.InsertKeyFrame(1, target, Ease(compositor)); animation.Duration = TimeSpan.FromMilliseconds(Math.Max(1, duration)); return animation;
        }
        internal static async Task Run(FrameworkElement owner, int duration, Action<Compositor> begin, Action settle)
        {
            if (duration == 0) { settle(); return; }
            var compositor = ElementCompositionPreview.GetElementVisual(owner).Compositor;
            var completion = new TaskCompletionSource(); var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, e) => completion.TrySetResult();
            try { begin(compositor); batch.End(); await completion.Task; settle(); }
            finally { batch.Dispose(); }
        }
    }
}
