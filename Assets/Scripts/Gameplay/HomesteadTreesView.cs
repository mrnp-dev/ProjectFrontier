using ProjectFrontier.Farm;
using UnityEngine;

namespace ProjectFrontier
{
    /// <summary>
    /// Draws the Homestead trees (#232): one SpriteRenderer per <see cref="TreeSpot"/>, built at runtime, no scene
    /// objects and no per-frame work. Swaps tree/stump sprites only when <see cref="TreeGrove.TreeChanged"/> fires.
    /// </summary>
    public sealed class HomesteadTreesView : MonoBehaviour
    {
        private const int TreeSortOrder = 8;   // same band as the cottage prop; the stump sits just under it

        private TreeGrove _grove;
        private SpriteRenderer[] _renderers;
        private Sprite _oak, _pine, _stump;

        public static HomesteadTreesView Create(TreeGrove grove, Transform parent, Material lit)
        {
            var go = new GameObject("HomesteadTrees");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<HomesteadTreesView>();
            view.Bind(grove, lit);
            return view;
        }

        private void Bind(TreeGrove grove, Material lit)
        {
            _grove = grove;
            _oak = PixelArtFactory.GetTreeSprite(false);
            _pine = PixelArtFactory.GetTreeSprite(true);
            _stump = PixelArtFactory.GetStumpSprite();
            _renderers = new SpriteRenderer[grove.Count];
            for (int i = 0; i < grove.Count; i++)
            {
                var child = new GameObject("Tree_" + i);
                child.transform.SetParent(transform, false);
                var sr = child.AddComponent<SpriteRenderer>();
                if (lit != null) sr.sharedMaterial = lit;
                _renderers[i] = sr;
                Refresh(i);
            }
            grove.TreeChanged += Refresh;
        }

        private void OnDestroy()
        {
            if (_grove != null) _grove.TreeChanged -= Refresh;
        }

        private void Refresh(int i)
        {
            if (_renderers == null || i < 0 || i >= _renderers.Length || _renderers[i] == null) return;
            TreeSpot spot = _grove.Spot(i);
            bool felled = _grove.State(i).Felled;
            Sprite s = felled ? _stump : (spot.Kind == TreeKind.Pine ? _pine : _oak);
            SpriteRenderer sr = _renderers[i];
            sr.sprite = s;
            sr.sortingOrder = felled ? TreeSortOrder - 1 : TreeSortOrder;
            // The sprite pivot is its centre: lift by half its height so the trunk base sits on the spot.
            sr.transform.position = new Vector3(spot.X, spot.Y + s.bounds.extents.y, 0f);
        }
    }
}
