using System.Threading.Tasks;
using Netherlands3D.DataTypeAdapters;
using Netherlands3D.Twin.Projects;
using UnityEngine;

namespace Netherlands3D.Twin.DataTypeAdapters
{
    [CreateAssetMenu(menuName = "Netherlands3D/Adapters/NL3DImportAdapter", fileName = "NL3DImportAdapter", order = 0)]
    public class NL3DImportAdapter : ScriptableObject, IDataTypeAdapter<Task<ProjectData>>
    {
        public bool Supports(LocalFile localFile)
        {
            return localFile.SourceUrl.ToLower().EndsWith(".nl3d");      
        }

        public async Task<ProjectData> Execute(LocalFile localFile)
        {
            string password = null;
            if (ProjectDataHandler.Instance.IsPasswordRequired(localFile.LocalFilePath))
                password = await ProjectDataHandler.Instance.RequestPassword(localFile.LocalFilePath);
            
            return ProjectDataHandler.Instance.LoadFromFile(localFile.LocalFilePath, password);
        }
    }
}
