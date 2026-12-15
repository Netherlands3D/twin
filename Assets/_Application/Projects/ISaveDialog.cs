using Netherlands3D.UI.Components;
using UnityEngine.Events;

namespace Netherlands3D.Twin.Projects
{
    public interface ISaveDialog
    {
        public UnityEvent<string> SaveRequested { get; }
        public void Show();
        public void Hide();
    }
}
