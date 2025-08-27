using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.ApplicationServices;

namespace MyRevit
{
    public class SimplifiedDBApp : IExternalDBApplication
    {
        public ExternalDBApplicationResult OnStartup(ControlledApplication app)
        {
            try
            {
                // All output goes to Desktop\revit folder
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Directory.CreateDirectory(outputPath);
                
                File.WriteAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                    $"SimplifiedDBApp started at {DateTime.Now}");
                
                // Subscribe to both events
                app.ApplicationInitialized += OnApplicationInitialized;
                app.DocumentOpened += OnDocumentOpened;
                
                return ExternalDBApplicationResult.Succeeded;
            }
            catch (Exception ex)
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Directory.CreateDirectory(outputPath);
                File.WriteAllText(Path.Combine(outputPath, "dbapp_startup_error.txt"), ex.ToString());
                return ExternalDBApplicationResult.Failed;
            }
        }
        
        private void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
        {
            try
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                File.AppendAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                    $"\nApplication initialized at {DateTime.Now}");
                    
                // Try to create a document and run automation immediately
                Application app = sender as Application;
                if (app != null)
                {
                    File.AppendAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                        $"\nAttempting to create new document...");
                        
                    try
                    {
                        Document doc = app.NewProjectDocument(UnitSystem.Imperial);
                        if (doc != null)
                        {
                            File.AppendAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                                $"\nCreated new document successfully");
                                
                            // Run automation
                            RunSimplifiedAutomation(doc);
                            
                            // Save document to Desktop/revit folder
                            string savePath = Path.Combine(outputPath, "automated_building.rvt");
                            SaveAsOptions saveOpts = new SaveAsOptions { OverwriteExistingFile = true };
                            doc.SaveAs(savePath, saveOpts);
                            
                            File.WriteAllText(Path.Combine(outputPath, "AUTOMATION_COMPLETE.txt"), 
                                $"Automation completed at {DateTime.Now}");
                        }
                    }
                    catch (Exception docEx)
                    {
                        File.AppendAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                            $"\nFailed to create document: {docEx.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Directory.CreateDirectory(outputPath);
                File.WriteAllText(Path.Combine(outputPath, "init_error.txt"), 
                    $"Error in ApplicationInitialized: {ex}");
            }
        }
        
        private void OnDocumentOpened(object sender, DocumentOpenedEventArgs e)
        {
            try
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                
                // Check if automation already ran
                if (File.Exists(Path.Combine(outputPath, "AUTOMATION_COMPLETE.txt")))
                    return;
                    
                File.AppendAllText(Path.Combine(outputPath, "dbapp_started.txt"), 
                    $"\nDocument opened: {e.Document.Title} at {DateTime.Now}");
                
                // Run automation on the opened document
                RunSimplifiedAutomation(e.Document);
                
                // Save document to Desktop/revit folder
                string savePath = Path.Combine(outputPath, "automated_building.rvt");
                SaveAsOptions saveOpts = new SaveAsOptions { OverwriteExistingFile = true };
                e.Document.SaveAs(savePath, saveOpts);
                
                File.WriteAllText(Path.Combine(outputPath, "AUTOMATION_COMPLETE.txt"), 
                    $"Automation completed at {DateTime.Now}");
            }
            catch (Exception ex)
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Directory.CreateDirectory(outputPath);
                File.WriteAllText(Path.Combine(outputPath, "document_opened_error.txt"), 
                    $"Error in DocumentOpened: {ex}");
            }
        }
        
        private void RunSimplifiedAutomation(Document doc)
        {
            try
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Level level = null;
                
                using (Transaction trans = new Transaction(doc, "Create Simple Building"))
                {
                    trans.Start();
                    
                    // Get first available level or create one
                    level = new FilteredElementCollector(doc)
                        .OfClass(typeof(Level))
                        .FirstElement() as Level;
                        
                    if (level == null)
                    {
                        level = Level.Create(doc, 0);
                    }
                    
                    // Get first available wall type
                    WallType wallType = new FilteredElementCollector(doc)
                        .OfClass(typeof(WallType))
                        .FirstElement() as WallType;
                        
                    if (wallType != null)
                    {
                        // Create a simple rectangular building
                        XYZ[] corners = new XYZ[]
                        {
                            new XYZ(0, 0, 0),
                            new XYZ(40, 0, 0),
                            new XYZ(40, 30, 0),
                            new XYZ(0, 30, 0)
                        };
                        
                        List<Wall> walls = new List<Wall>();
                        for (int i = 0; i < 4; i++)
                        {
                            Line line = Line.CreateBound(corners[i], corners[(i + 1) % 4]);
                            Wall wall = Wall.Create(doc, line, wallType.Id, level.Id, 10, 0, false, false);
                            walls.Add(wall);
                        }
                        
                        File.WriteAllText(Path.Combine(outputPath, "walls_created.txt"), 
                            $"Created {walls.Count} walls at {DateTime.Now}");
                    }
                    
                    trans.Commit();
                }
                
                // Export floor plan
                using (Transaction trans = new Transaction(doc, "Export Plan"))
                {
                    trans.Start();
                    
                    try
                    {
                        // Find or create floor plan view
                        ViewPlan floorPlan = new FilteredElementCollector(doc)
                            .OfClass(typeof(ViewPlan))
                            .Cast<ViewPlan>()
                            .FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan);
                        
                        if (floorPlan == null)
                        {
                            // Create floor plan view
                            ViewFamilyType viewFamilyType = new FilteredElementCollector(doc)
                                .OfClass(typeof(ViewFamilyType))
                                .Cast<ViewFamilyType>()
                                .FirstOrDefault(x => x.ViewFamily == ViewFamily.FloorPlan);
                                
                            if (viewFamilyType != null && level != null)
                            {
                                floorPlan = ViewPlan.Create(doc, viewFamilyType.Id, level.Id);
                            }
                        }
                        
                        if (floorPlan != null)
                        {
                            // Export as image
                            ImageExportOptions imgOptions = new ImageExportOptions();
                            imgOptions.FilePath = Path.Combine(outputPath, "FloorPlan");
                            imgOptions.FitDirection = FitDirectionType.Horizontal;
                            imgOptions.ZoomType = ZoomFitType.FitToPage;
                            imgOptions.ImageResolution = ImageResolution.DPI_150;
                            imgOptions.ExportRange = ExportRange.SetOfViews;
                            imgOptions.SetViewsAndSheets(new List<ElementId> { floorPlan.Id });
                            
                            doc.ExportImage(imgOptions);
                            
                            File.WriteAllText(Path.Combine(outputPath, "export_success.txt"), 
                                $"Exported floor plan at {DateTime.Now}");
                        }
                    }
                    catch (Exception ex)
                    {
                        File.WriteAllText(Path.Combine(outputPath, "export_error.txt"), 
                            $"Export error: {ex.Message}");
                    }
                    
                    trans.Commit();
                }
                
            }
            catch (Exception ex)
            {
                string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                string outputPath = Path.Combine(desktopPath, "revit");
                Directory.CreateDirectory(outputPath);
                File.WriteAllText(Path.Combine(outputPath, "automation_error.txt"), 
                    $"Automation error: {ex}");
            }
        }
        
        public ExternalDBApplicationResult OnShutdown(ControlledApplication app)
        {
            return ExternalDBApplicationResult.Succeeded;
        }
    }
}