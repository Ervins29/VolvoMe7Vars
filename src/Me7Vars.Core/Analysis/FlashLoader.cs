namespace Me7Vars.Core.Analysis;

/// <summary>Reads a flash image, padding anything shorter than 1 MB with 0xFF.</summary>
public sealed class FlashLoader : IFlashLoader
{
    public byte[] Load(string path)
    {
        var d = File.ReadAllBytes(path);
        if (d.Length >= 0x100000) return d;
        var p = new byte[0x100000];
        Array.Fill(p, (byte)0xFF);
        d.CopyTo(p, 0);
        return p;
    }
}
