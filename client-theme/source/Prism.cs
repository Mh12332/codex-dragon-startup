using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

// ps_2_0 allows the same render on WPF hardware and the offline proof renderer.
sealed partial class Prism : ShaderEffect
{
    static readonly DependencyProperty InputProperty =
        RegisterPixelShaderSamplerProperty("Input", typeof(Prism), 0, SamplingMode.Bilinear);
    static readonly DependencyProperty LensProperty =
        DependencyProperty.Register("Lens", typeof(Point4D), typeof(Prism),
            new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(0)));
    public Prism()
    {
        var shader = new PixelShader();
        using (var stream = new MemoryStream(Convert.FromBase64String(Bytecode)))
            shader.SetStreamSource(stream);
        shader.Freeze();
        PixelShader = shader;
        UpdateShaderValue(InputProperty);
        UpdateShaderValue(LensProperty);
    }
    public void Position(Point iris, double phase, double strength)
    {
        SetValue(LensProperty, new Point4D(iris.X, iris.Y, phase, strength));
    }
}
