namespace MyEngine.Core.UI;

/// <summary>
/// Renderer-independent UI tree node. UiSceneAdapter mirrors the GameObject hierarchy into this shape;
/// keeping the core tree independent makes layout, hit-testing and ordering testable headlessly.
/// </summary>
public sealed class UiNode
{
    private readonly List<UiNode> _children = new();
    private UiLayoutSpec _layout;
    private bool _active = true;
    private bool _clipChildren;

    public Guid Id { get; }
    public UiNode? Parent { get; private set; }
    public IReadOnlyList<UiNode> Children => _children;
    public UiLayoutSpec Layout { get => _layout; set { if (_layout.Equals(value)) return; _layout = value; MarkDirty(); } }
    public UiRectF ComputedRect { get; internal set; }
    /// <summary>Inherited clip in canvas coordinates, including the canvas boundary.</summary>
    public UiRectF ComputedClipRect { get; internal set; }
    public bool Active { get => _active; set { if (_active == value) return; _active = value; MarkDirty(); } }
    /// <summary>Clips descendants to this node's rectangle; the node itself uses its inherited clip.</summary>
    public bool ClipChildren { get => _clipChildren; set { if (_clipChildren == value) return; _clipChildren = value; Tree?.Invalidate(); } }
    public bool HitTestVisible { get; set; } = true;
    public bool BlocksPointer { get; set; } = true;
    public bool IsHovered { get; internal set; }
    public bool IsPressed { get; internal set; }
    public int CanvasSortOrder { get; internal set; }
    internal bool Dirty { get; private set; } = true;
    internal UiTree? Tree { get; private set; }
    internal int AttachmentVersion { get; private set; }
    public bool ActiveInHierarchy
    {
        get
        {
            for (UiNode? node = this; node != null; node = node.Parent)
                if (!node.Active) return false;
            return true;
        }
    }

    public UiNode(Guid? id = null, UiLayoutSpec? layout = null)
    {
        Id = id ?? Guid.NewGuid();
        _layout = layout ?? new UiLayoutSpec(UiVec2.Zero, UiVec2.Zero, UiVec2.Zero, UiVec2.Zero, UiVec2.Zero);
    }

    public void AddChild(UiNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (ReferenceEquals(child, this) || child.IsAncestorOf(this))
            throw new InvalidOperationException("A UI node cannot be parented to itself or one of its descendants.");
        if (ReferenceEquals(child.Parent, this)) return;
        child.Detach();
        child.Parent = this;
        _children.Add(child);
        child.SetTree(Tree);
        child.MarkDirty();
        Tree?.Invalidate();
    }

    public bool RemoveChild(UiNode child)
    {
        if (!_children.Remove(child)) return false;
        child.Parent = null;
        child.SetTree(null);
        child.MarkDirty();
        Tree?.Invalidate();
        return true;
    }

    /// <summary>Changes DFS order without changing the layout or parent.</summary>
    public void SetChildIndex(UiNode child, int index)
    {
        if (index < 0 || index >= _children.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (ReferenceEquals(_children[index], child)) return;
        int previous = _children.IndexOf(child);
        if (previous < 0) throw new ArgumentException("Node is not a child.", nameof(child));
        if (previous == index) return;
        _children.RemoveAt(previous);
        _children.Insert(index, child);
        Tree?.Invalidate();
    }

    internal void Detach()
    {
        if (Parent != null) Parent.RemoveChild(this);
        else Tree?.RemoveRoot(this);
    }

    internal void SetTree(UiTree? tree)
    {
        if (!ReferenceEquals(Tree, tree)) AttachmentVersion++;
        Tree = tree;
        for (int i = 0; i < _children.Count; i++) _children[i].SetTree(tree);
    }

    internal void MarkDirty()
    {
        Tree?.Invalidate();
        if (Dirty) return;
        Dirty = true;
        for (int i = 0; i < _children.Count; i++) _children[i].MarkDirty();
    }

    internal void ClearDirty() => Dirty = false;

    private bool IsAncestorOf(UiNode candidate)
    {
        for (var node = candidate; node != null; node = node.Parent)
            if (ReferenceEquals(node, this)) return true;
        return false;
    }
}

/// <summary>Owns the root nodes and reusable visit buffer for one UI canvas.</summary>
public sealed class UiTree
{
    private readonly List<UiNode> _roots = new();
    private readonly List<UiNode> _visitBuffer = new();
    private bool _invalidated = true;
    private int _sortOrder;

    public int SortOrder { get => _sortOrder; set { if (_sortOrder == value) return; _sortOrder = value; Invalidate(); } }
    public UiRectF CanvasRect { get; private set; }
    /// <summary>Number of rectangles calculated by the last Rebuild; zero on the stable path.</summary>
    public int LastLayoutCalculationCount { get; private set; }
    public IReadOnlyList<UiNode> Roots => _roots;
    public IReadOnlyList<UiNode> VisitOrder => _visitBuffer;

    public void AddRoot(UiNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.Parent == null && ReferenceEquals(node.Tree, this)) return;
        node.Detach();
        _roots.Add(node);
        node.SetTree(this);
        node.MarkDirty();
        Invalidate();
    }

    public bool RemoveRoot(UiNode node)
    {
        if (!_roots.Remove(node)) return false;
        node.SetTree(null);
        node.MarkDirty();
        Invalidate();
        return true;
    }

    public void SetRootIndex(UiNode node, int index)
    {
        if (index < 0 || index >= _roots.Count) throw new ArgumentOutOfRangeException(nameof(index));
        if (ReferenceEquals(_roots[index], node)) return;
        int previous = _roots.IndexOf(node);
        if (previous < 0) throw new ArgumentException("Node is not a root.", nameof(node));
        if (previous == index) return;
        _roots.RemoveAt(previous);
        _roots.Insert(index, node);
        Invalidate();
    }

    internal void Invalidate() => _invalidated = true;

    public void Rebuild(UiRectF canvasRect)
    {
        LastLayoutCalculationCount = 0;
        bool resized = !CanvasRect.Equals(canvasRect);
        if (!_invalidated && !resized) return;
        CanvasRect = canvasRect;
        _visitBuffer.Clear();
        for (int i = 0; i < _roots.Count; i++) Visit(_roots[i], canvasRect, canvasRect, resized);
        _invalidated = false;
    }

    private void Visit(UiNode node, UiRectF parentRect, UiRectF inheritedClip, bool parentChanged)
    {
        if (!node.Active) return;
        node.CanvasSortOrder = SortOrder;
        bool changed = parentChanged || node.Dirty;
        if (changed)
        {
            node.ComputedRect = LayoutMath.Compute(parentRect, node.Layout);
            LastLayoutCalculationCount++;
        }
        node.ComputedClipRect = inheritedClip;
        node.ClearDirty();
        _visitBuffer.Add(node);
        var childClip = node.ClipChildren ? inheritedClip.Intersect(node.ComputedRect) : inheritedClip;
        for (int i = 0; i < node.Children.Count; i++) Visit(node.Children[i], node.ComputedRect, childClip, changed);
    }
}
