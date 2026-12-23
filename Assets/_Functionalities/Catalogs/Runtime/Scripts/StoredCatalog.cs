using System;
using System.Runtime.Serialization;

namespace Netherlands3D.Twin.Functionalities.Catalogs
{
    [Serializable]
    [DataContract(Namespace = "https://netherlands3d.eu/schemas/projects/catalogs", Name = "Catalog")]
    public class StoredCatalog
    {
        [DataMember] public string Id;
        [DataMember] public Uri Uri;
        [DataMember] public string Title;

        public StoredCatalog(string id, string title, Uri uri)
        {
            Id = id;
            Uri = uri;
            Title = title;
        }
    }
}
