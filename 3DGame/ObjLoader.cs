using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

public static class ObjLoader
{
    public static VertexPositionNormalTexture[] Load(string path)
    {
        // OBJ — текстовый формат. Здесь намеренно читаются только позиции `v`
        // и грани `f`: для геометрии платформ этого достаточно.
        var positions = new List<Vector3>();
        var output = new List<VertexPositionNormalTexture>();

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.StartsWith("v ", StringComparison.Ordinal))
            {
                var p = Split(line);
                positions.Add(new Vector3(Parse(p[1]), Parse(p[2]), Parse(p[3])));
            }
            else if (line.StartsWith("f ", StringComparison.Ordinal))
            {
                var parts = Split(line);
                if (parts.Length < 4) continue;
                var face = parts.Skip(1).Select(p => ResolveIndex(p, positions.Count)).ToArray();

                // Blender может записать грань из 4+ углов. Превращаем её в
                // веер треугольников: (0,1,2), (0,2,3), ...
                for (var i = 1; i < face.Length - 1; i++)
                    AddTriangle(output, positions[face[0]], positions[face[i]], positions[face[i + 1]]);
            }
        }

        if (output.Count == 0)
            throw new InvalidDataException("no faces found");
        return output.ToArray();
    }

    private static void AddTriangle(List<VertexPositionNormalTexture> output, Vector3 a, Vector3 b, Vector3 c)
    {
        // Нормаль нужна освещению. Вычисляем одну нормаль на весь треугольник —
        // для кубических платформ это даёт правильные резкие грани.
        var cross = Vector3.Cross(b - a, c - a);
        if (cross.LengthSquared() < 0.0000001f) return;
        var normal = Vector3.Normalize(cross);
        output.Add(new VertexPositionNormalTexture(a, normal, Vector2.Zero));
        output.Add(new VertexPositionNormalTexture(b, normal, Vector2.Zero));
        output.Add(new VertexPositionNormalTexture(c, normal, Vector2.Zero));
    }

    private static int ResolveIndex(string token, int count)
    {
        var value = int.Parse(token.Split('/')[0], CultureInfo.InvariantCulture);
        var index = value > 0 ? value - 1 : count + value;
        if (index < 0 || index >= count) throw new InvalidDataException("bad vertex index");
        return index;
    }

    private static float Parse(string value) => float.Parse(value, CultureInfo.InvariantCulture);
    private static string[] Split(string value) => value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}