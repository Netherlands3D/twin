using UnityEngine.Events;
using UnityEngine.UIElements;

namespace Netherlands3D.Twin.Projects
{
    public interface ILoadDialog
    {
        public VisualElement UIElement { get; }
        public UnityEvent<string> PasswordSet { get; }
        public void OnPasswordAccepted (bool accepted);
        public void Show();
        public void Hide();
    }
}
