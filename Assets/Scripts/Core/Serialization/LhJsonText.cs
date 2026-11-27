using System.IO;
using System.Text;

// How saved work states and exports are stored: UTF-8 with a byte order mark, the bytes
// File.WriteAllText(path, text, Encoding.UTF8) produces. Reading accepts text with or without a byte order mark,
// like File.ReadAllText(path, Encoding.UTF8). The stream is left open.
public static class LhJsonText
{
    private const int BufferSize = 4096;

    public static void Write(Stream stream, string text)
    {
        using (var writer = new StreamWriter(stream, Encoding.UTF8, BufferSize, true))
        {
            writer.Write(text);
        }
    }

    public static string Read(Stream stream)
    {
        using (var reader = new StreamReader(stream, Encoding.UTF8, true, BufferSize, true))
        {
            return reader.ReadToEnd();
        }
    }
}
