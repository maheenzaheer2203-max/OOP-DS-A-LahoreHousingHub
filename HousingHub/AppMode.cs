namespace HousingHub;

// Tests can run the reference-data screens internally; normal launch always enables the real local workspace.
internal static class AppMode
{
    public static bool Live { get; set; }
    internal static bool Presentation { get; set; }
    internal static string? TestDataDirectory { get; set; }
    private static string ProjectDataDirectory()
    {
        for(var folder=new DirectoryInfo(AppContext.BaseDirectory);folder!=null;folder=folder.Parent)
        {
            if(!File.Exists(Path.Combine(folder.FullName,"LahoreHousingHub.sln"))) continue;
            var shared=Path.Combine(folder.FullName,"HousingHub","bin","LahoreHousingHubActualFinal","workspace-data");
            if(Directory.Exists(shared))return shared;
        }
        return Path.Combine(AppContext.BaseDirectory,"workspace-data");
    }
    public static string DataDirectory
    {
        get { string path=TestDataDirectory??(Presentation?Path.Combine(AppContext.BaseDirectory,"presentation-data"):Live?(Environment.GetEnvironmentVariable("HOUSINGHUB_DATA_DIRECTORY")??ProjectDataDirectory()):AppContext.BaseDirectory);Directory.CreateDirectory(path);return path; }
    }
}
