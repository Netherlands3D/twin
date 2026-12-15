using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    public interface ISaveDialog
    {
        public VisualElement UIElement { get; }
        public UnityEvent<string> SaveRequested { get; }
        public void Show();
        public void Hide();
    }
}
