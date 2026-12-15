using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    public interface ILoadDialog
    {
        public VisualElement UIElement { get; }
        public UnityEvent<string> LoadRequested { get; }
        public void Show();
        public void Hide();
    }
}
