namespace MarkDownViewer.Core;

public sealed class DocNode
{
    public required string Path { get; init; }
    public required string Title { get; init; }
    public int Depth { get; init; }
    /// <summary>PDF-Blatt: wird im Baum angezeigt, aber nicht als Markdown ausgewertet.</summary>
    public bool IsPdf { get; init; }
    /// <summary>Bild-Blatt (nur mit der Option „Bilder im Baum“).</summary>
    public bool IsImage { get; init; }
    public List<DocNode> Children { get; } = [];
}

public static class DocumentTree
{
    /// <summary>
    /// Baut den Dokumentenbaum ab <paramref name="rootPath"/>. Breitensuche: Jedes Dokument hängt unter dem
    /// flachsten Dokument, das es verlinkt. Rück- und Mehrfachverweise (Zyklen) erzeugen keine Dubletten.
    /// </summary>
    public static DocNode Build(string rootPath, MarkdownEngine engine, int maxNodes = 2000, int maxDepth = 50)
    {
        rootPath = Path.GetFullPath(rootPath);
        var claimed = new HashSet<string>(LinkResolver.PathComparer) { rootPath };
        var root = new DocNode { Path = rootPath, Title = engine.GetTitle(rootPath), Depth = 0 };
        var queue = new Queue<DocNode>();
        queue.Enqueue(root);
        var count = 1;
        while (queue.Count > 0 && count < maxNodes)
        {
            var node = queue.Dequeue();
            if (node.Depth >= maxDepth) continue;
            foreach (var pdf in engine.GetLinkedPdfFiles(node.Path))
            {
                if (count >= maxNodes) break;
                if (!claimed.Add(pdf)) continue;
                node.Children.Add(new DocNode { Path = pdf, Title = Path.GetFileName(pdf), Depth = node.Depth + 1, IsPdf = true });
                count++;
            }
            if (engine.ImagesInTree)
                foreach (var img in engine.GetLinkedImageFiles(node.Path))
                {
                    if (count >= maxNodes) break;
                    if (!claimed.Add(img)) continue;
                    node.Children.Add(new DocNode { Path = img, Title = Path.GetFileName(img), Depth = node.Depth + 1, IsImage = true });
                    count++;
                }
            foreach (var child in engine.GetLinkedMarkdownFiles(node.Path))
            {
                if (count >= maxNodes) break;
                if (!claimed.Add(child)) continue;
                var c = new DocNode { Path = child, Title = engine.GetTitle(child), Depth = node.Depth + 1 };
                node.Children.Add(c);
                queue.Enqueue(c);
                count++;
            }
        }
        return root;
    }

    /// <summary>Alle Markdown-Dokumente in Lesereihenfolge (Tiefendurchlauf des Baums), jedes genau einmal. PDF-Blätter sind nicht enthalten (siehe <see cref="FlattenPdfs"/>).</summary>
    public static IReadOnlyList<DocNode> Flatten(DocNode root)
    {
        var list = new List<DocNode>();
        void Walk(DocNode n) { if (!n.IsPdf && !n.IsImage) list.Add(n); foreach (var c in n.Children) Walk(c); }
        Walk(root);
        return list;
    }

    /// <summary>Alle PDF-Blätter des Baums.</summary>
    public static IReadOnlyList<DocNode> FlattenPdfs(DocNode root)
    {
        var list = new List<DocNode>();
        void Walk(DocNode n) { if (n.IsPdf) list.Add(n); foreach (var c in n.Children) Walk(c); }
        Walk(root);
        return list;
    }
}
