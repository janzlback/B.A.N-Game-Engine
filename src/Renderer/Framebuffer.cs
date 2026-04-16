using Silk.NET.OpenGL;
using BANEngine.Core;

namespace BANEngine.Rendering;

public class Framebuffer : IDisposable
{
    private readonly GL _gl;
    public uint FBO { get; private set; }
    public uint ColorTexture { get; private set; }
    public uint DepthRenderbuffer { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }

    public Framebuffer(GL gl, int width, int height)
    {
        _gl = gl;
        Width = width;
        Height = height;
        Create();
    }

    private void Create()
    {
        FBO = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, FBO);

        // Color attachment
        ColorTexture = _gl.GenTexture();
        _gl.BindTexture(TextureTarget.Texture2D, ColorTexture);
        unsafe
        {
            _gl.TexImage2D(TextureTarget.Texture2D, 0, InternalFormat.Rgba8,
                (uint)Width, (uint)Height, 0,
                PixelFormat.Rgba, PixelType.UnsignedByte, null);
        }
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
            TextureTarget.Texture2D, ColorTexture, 0);

        // Depth renderbuffer
        DepthRenderbuffer = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, DepthRenderbuffer);
        _gl.RenderbufferStorage(RenderbufferTarget.Renderbuffer, InternalFormat.Depth24Stencil8,
            (uint)Width, (uint)Height);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthStencilAttachment,
            RenderbufferTarget.Renderbuffer, DepthRenderbuffer);

        var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete)
            Logger.Error($"Framebuffer incomplete: {status}");

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    public void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0) return;
        if (width == Width && height == Height) return;

        DeleteGLObjects();
        Width = width;
        Height = height;
        Create();
    }

    public void Bind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, FBO);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);
    }

    public void Unbind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    private void DeleteGLObjects()
    {
        if (FBO != 0) { _gl.DeleteFramebuffer(FBO); FBO = 0; }
        if (ColorTexture != 0) { _gl.DeleteTexture(ColorTexture); ColorTexture = 0; }
        if (DepthRenderbuffer != 0) { _gl.DeleteRenderbuffer(DepthRenderbuffer); DepthRenderbuffer = 0; }
    }

    public void Dispose()
    {
        DeleteGLObjects();
    }
}
