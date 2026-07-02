# Each Widget Is A Real Window

Each widget instance is represented by a real WPF window rather than a region inside one large transparent window. This makes click-through, z-order, locking, lifecycle isolation, and later per-widget behavior easier to control independently.
