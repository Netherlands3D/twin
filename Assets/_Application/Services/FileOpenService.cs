using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using JetBrains.Annotations;
using UnityEngine;
using SFB;
using UnityEngine.Audio;
using UnityEngine.Events;
using Netherlands3D.Services;
using Netherlands3D.Twin;
using Netherlands3D.Twin.Configuration;
using Netherlands3D.Twin.Functionalities;

#if !UNITY_EDITOR && UNITY_WEBGL
using Netherlands3D.JavascriptConnection;
#endif

public class FileOpenService : MonoBehaviour //todo: the FileOpener prefab should no longer rely on the scriptable event after transition to UI Toolkit
{
    [DllImport("__Internal")]
    [UsedImplicitly]
    private static extern void BrowseForFile(string inputFieldName);
    
    [DllImport("__Internal")]
    private static extern void SetAllowedDropExtensions(string extensions);
    
    [DllImport("__Internal")]
    private static extern void SetFileImporterCallbackObject(string objectName);
    
    public UnityEvent<string> filesImportedEvent;

    [DllImport("__Internal")]
    private static extern void InitializeIndexedDB(string dataPath);
    
    [DllImport("__Internal")]
    private static extern void SyncFilesFromIndexedDB(string callbackObject,string callbackMethod);

    [DllImport("__Internal")]
    private static extern void SyncFilesToIndexedDB(string callbackObject, string callbackMethod);
    

    private Action<string> callbackAddress;
    private List<string> filenames = new List<string>();
    private int numberOfFilesToLoad = 0;
    private int fileCount = 0;

    [Tooltip("Allowed selection multiple files")] [SerializeField]
    private bool multiSelect = false;

    public UnityEvent<string> onFilesSelected = new();
    public UnityEvent<string> onFilesNotSupported = new();
    
    private List<string> allowedDragAndDropFileTypes = new();

    [SerializeField] private Configurator configurator;
    

#if !UNITY_EDITOR && UNITY_WEBGL
    private string fileInputName = string.Empty;
    private DrawHTMLOverCanvas javaScriptInput;
#endif

    private void Awake()
    {
#if !UNITY_EDITOR && UNITY_WEBGL
        InitializeIndexedDB(Application.persistentDataPath);
        SetFileImporterCallbackObject(this.gameObject.name);
#endif
    }
    
    private void Start()
    {
        var configuration = configurator.Configuration;
        foreach (string extension in configuration.SupportedFileTypes)
            AddSupportedDragAndDropExtention(extension);
        
#if !UNITY_EDITOR && UNITY_WEBGL
        CreateJavaScriptImporter();
#endif
        AddFunctionalityListeners();
        configurator.OnLoaded.AddListener(OnConfigurationLoaded);
    }

    private void OnConfigurationLoaded(Configuration _)
    {
        AddFunctionalityListeners();
    }

    private void AddFunctionalityListeners()
    {
        var configuration = configurator.Configuration;

        foreach (var functionality in configuration.Functionalities)
        {
            functionality.OnFunctionalityChanged.RemoveListener(UpdateFunctionalityExtension);
            functionality.OnFunctionalityChanged.AddListener(UpdateFunctionalityExtension);
            UpdateFunctionalityExtension(functionality);
        }
    }



#if !UNITY_EDITOR && UNITY_WEBGL
    private void CreateJavaScriptImporter()
    {
        fileInputName = "_" + gameObject.GetInstanceID();

        // Each FileOpen gets its own DrawHTMLOverCanvas and HTML input element
        javaScriptInput = gameObject.AddComponent<DrawHTMLOverCanvas>();
        javaScriptInput.AlignObjectID(fileInputName, false);

        SetAllowedDropExtensions(string.Join(",", allowedDragAndDropFileTypes));
    }

    private void SetJavaScriptFileExtensions(string fileExtentions)
    {
        javaScriptInput.SetupInput(fileInputName, fileExtentions, multiSelect);
    }
    
#endif

    public void ClickNativeButton() //called in the jslib
    {
    }
    
    public void UnsupportedFileDropped(string fileNames)
    {
        onFilesNotSupported.Invoke(fileNames);
    }


    public void OpenFileBrowser()
    {
        OpenFile(string.Join(",", allowedDragAndDropFileTypes));
    }

    /// <summary>
    /// Opens the File browser to pick a file to import
    /// </summary>
    public void OpenFile(string fileExtentions)
    {
        OpenFile(fileExtentions, SendResults);
    }

    public void OpenFile(string fileExtentions, Action<string> onComplete)
    {
        onComplete ??= SendResults;
#if !UNITY_EDITOR && UNITY_WEBGL
        SetCallbackAddress(onComplete);
        SetJavaScriptFileExtensions(fileExtentions);
        BrowseForFile(fileInputName);
#else
        string[] fileExtentionNames = fileExtentions
            .Split(',')
            .Select(ext => ext.Trim().ToLowerInvariant())
            .ToArray();

        ExtensionFilter[] extentionfilters = new ExtensionFilter[1];
        extentionfilters[0] = new ExtensionFilter("Allowed files", fileExtentionNames);
        string[] filenames = SFB.StandaloneFileBrowser.OpenFilePanel("select file(s)", "", extentionfilters, multiSelect);
        string resultingFiles = "";
        for (int i = 0; i < filenames.Length; i++)
        {
            if (string.IsNullOrEmpty(filenames[i])) continue;

            string extension = System.IO.Path.GetExtension(filenames[i]).TrimStart('.').ToLowerInvariant();
            if (!fileExtentionNames.Contains(extension))
            {
                Debug.LogWarning("Unsupported file type: " + filenames[i]);
                continue;
            }
            string destinationFolder = Application.persistentDataPath;
            string originalFileName = System.IO.Path.GetFileName(filenames[i]);
            string destinationPath = System.IO.Path.Combine(destinationFolder, originalFileName);
            int counter = 1;
            string fileNameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(originalFileName);
            string fileExtension = System.IO.Path.GetExtension(originalFileName);
            while (System.IO.File.Exists(destinationPath))
            {
                string newFileName = $"{fileNameWithoutExtension}({counter}){fileExtension}";
                destinationPath = System.IO.Path.Combine(destinationFolder, newFileName);
                counter++;
            }
            System.IO.File.Copy(filenames[i], destinationPath, false);
            resultingFiles += System.IO.Path.GetFileName(destinationPath) + ",";
        }

        onComplete(resultingFiles);
#endif
    }

    public void FileSelectionCancelled() //called in the jslib
    {
        var callback = callbackAddress;
        callbackAddress = null;
        callback?.Invoke(string.Empty);
    }

    public void SendResults(string filePaths)
    {
        if (string.IsNullOrEmpty(filePaths))
            return;

        Debug.Log("button received: " + filePaths);
        onFilesSelected.Invoke(filePaths);
    }

    public void AddSupportedDragAndDropExtention(string extension)
    {
        if(allowedDragAndDropFileTypes.Contains(extension)) return;
        
        allowedDragAndDropFileTypes.Add(extension);
        Debug.Log(string.Join(",", allowedDragAndDropFileTypes));
#if !UNITY_EDITOR && UNITY_WEBGL
        SetAllowedDropExtensions(string.Join(",", allowedDragAndDropFileTypes));
#endif
    }

    public void RemoveSupportedDragAndDropExtention(string extension)
    {
        if (allowedDragAndDropFileTypes.Remove(extension))
        {
            Debug.Log(string.Join(",", allowedDragAndDropFileTypes));
#if !UNITY_EDITOR && UNITY_WEBGL
            SetAllowedDropExtensions(string.Join(",", allowedDragAndDropFileTypes));
#endif
        }
    }

    public void SetCallbackAddress(Action<string> callback)
    {
        Debug.Log("Callback set for FileInputIndexedDB");
        callbackAddress = callback;
    }

    // Called from javascript, the total number of files that are being loaded.
    public void FileCount(int count)
    {
        numberOfFilesToLoad = count;
        fileCount = 0;
        filenames = new List<string>();
        Debug.Log("expecting " + count + " files");

        StartCoroutine(WaitForFilesToBeLoaded());
    }

    //called from javascript
    public void LoadFile(string filename)
    {
        filenames.Add(filename);
        fileCount++;
        Debug.Log("received: " + filename);
    }

    // called from javascript
    public void LoadFileError(string name)
    {
        fileCount++;
        //LoadingScreen.Instance.Hide();
        Debug.Log("unable to load " + name);
    }

    // runs while javascript is busy saving files to indexedDB.
    IEnumerator WaitForFilesToBeLoaded()
    {
        while (fileCount < numberOfFilesToLoad)
        {
            yield return null;
        }
        numberOfFilesToLoad = 0;
        fileCount = 0;
        ProcessFiles();
    }

    public void ProcessFiles()
    {
        // start js-function to update the contents of application.persistentdatapath to match the contents of indexedDB.
        SyncFilesFromIndexedDB(this.gameObject.name, "IndexedDBUpdated");
    }

    public void IndexedDBUpdated() // called from SyncFilesFromIndexedDB
    {
        ProcessAllFiles();
    }

    void ProcessAllFiles()
    {
        var files = string.Join(",", filenames);
        if (callbackAddress == null)
        {
            Debug.Log("FileInputIndexedDB: No callback set. Using default file import event.");
            filesImportedEvent.Invoke(files);
        }
        else
        {
            var callback = callbackAddress;
            callbackAddress = null;
            callback(files);
        }
    }

    public void IndexedDBSyncCompleted()
    {
        Debug.Log("Synced Unity file changes back to IndexedDB");
    }

    public void ClearDatabase(bool succes)
    {
#if !UNITY_EDITOR && UNITY_WEBGL
        filenames.Clear();
        if (succes)
        {
            SyncFilesToIndexedDB(this.gameObject.name,"IndexedDBSyncCompleted");
        }
#endif
    }

    private void UpdateFunctionalityExtension(Functionality functionality)
    {
        if (functionality.Data is not FileExtensionFunctionalityData data)
            return;

        if (string.IsNullOrEmpty(data.FileExtention))
            return;

        if (functionality.IsEnabled)
            AddSupportedDragAndDropExtention(data.FileExtention);
        else
            RemoveSupportedDragAndDropExtention(data.FileExtention);
    }

    private void RemoveFunctionalityListeners()
    {
        var configuration = configurator.Configuration;
        if (configuration == null) return;

        foreach (var functionality in configuration.Functionalities)
        {
            functionality.OnFunctionalityChanged.RemoveListener(UpdateFunctionalityExtension);
        }
    }

    private void OnDestroy()
    {
        configurator.OnLoaded.RemoveListener(OnConfigurationLoaded);
        RemoveFunctionalityListeners();
    }
}
