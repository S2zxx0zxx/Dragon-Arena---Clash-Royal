using DragonArena.V5;

int count = 0;
void Check(bool ok, string name)
{
    if (!ok) throw new Exception("FAIL: " + name);
    count++;
    Console.WriteLine("PASS: " + name);
}
bool Equal(float a, float b) => Math.Abs(a-b) < 0.00001f;

Check(Equal(SplashRevealCurve.Progress(0f, 0.65f), 0f), "start");
Check(Equal(SplashRevealCurve.Progress(0.65f, 0.65f), 1f), "finish");
Check(Equal(SplashRevealCurve.Progress(5f, 0.65f), 1f), "clamp late");
Check(Equal(SplashRevealCurve.Progress(-1f, 0.65f), 0f), "negative elapsed");
Check(Equal(SplashRevealCurve.Progress(0f, 0f), 1f), "zero-duration fallback");
Check(Equal(SplashRevealCurve.Progress(0f, float.NaN), 1f), "invalid duration fallback");
Check(Equal(SplashRevealCurve.Progress(float.NaN, 1f), 0f), "invalid elapsed");
Check(Equal(SplashRevealCurve.Progress(0f, float.PositiveInfinity), 1f), "infinite duration fallback");
Check(Equal(SplashRevealCurve.AlphaFactor(0f), 0.25f), "initial opacity");
Check(Equal(SplashRevealCurve.ScaleFactor(0f), 0.94f), "initial scale");
Check(Equal(SplashRevealCurve.AlphaFactor(1f), 1f), "final opacity restored");
Check(Equal(SplashRevealCurve.ScaleFactor(1f), 1f), "final scale restored");
float alpha = 0f, scale = 0f;
bool monotone = true;
for (int i = 0; i <= 1000; i++)
{
    float p = i / 1000f;
    float a = SplashRevealCurve.AlphaFactor(p);
    float s = SplashRevealCurve.ScaleFactor(p);
    monotone &= a >= alpha && s >= scale && a <= 1f && s <= 1f;
    alpha = a; scale = s;
}
Check(monotone, "1001 samples monotonic and bounded");
Check(Equal(SplashRevealCurve.Ease(float.NaN), 0f), "NaN easing guard");
Console.WriteLine($"All {count} curve assertions passed; Unity integration not tested.");
