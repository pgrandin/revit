using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.ApplicationServices;

namespace MyRevit
{
    // IExternalDBApplication runs without UI - better for automation
    public class AutomationDBApp : IExternalDBApplication
    {
        public ExternalDBApplicationResult OnStartup(ControlledApplication app)
        {
            try
            {
                // Write startup marker
                string markerPath = @"C:\Temp\RevitOutput\dbapp_started.txt";
                Directory.CreateDirectory(Path.GetDirectoryName(markerPath));
                File.WriteAllText(markerPath, $"DBApp started at {DateTime.Now}");
                
                // Subscribe to document opened event
                app.DocumentOpened += OnDocumentOpened;
                
                // Subscribe to application initialized
                app.ApplicationInitialized += OnApplicationInitialized;
                
                return ExternalDBApplicationResult.Succeeded;
            }
            catch (Exception ex)
            {
                File.WriteAllText(@"C:\Temp\RevitOutput\dbapp_error.txt", ex.ToString());
                return ExternalDBApplicationResult.Failed;
            }
        }
        
        private void OnApplicationInitialized(object sender, ApplicationInitializedEventArgs e)
        {
            try
            {
                File.AppendAllText(@"C:\Temp\RevitOutput\dbapp_started.txt", 
                    $"\nApplication initialized at {DateTime.Now}");
                    
                // Try to create a new document and run automation
                Application app = sender as Application;
                if (app != null)
                {
                    // Create new document
                    Document doc = app.NewProjectDocument(UnitSystem.Imperial);
                    if (doc != null)
                    {
                        File.AppendAllText(@"C:\Temp\RevitOutput\dbapp_started.txt", 
                            $"\nCreated new document: {doc.Title}");
                            
                        // Run our automation
                        RunAutomation(doc);
                    }
                }
            }
            catch (Exception ex)
            {
                File.AppendAllText(@"C:\Temp\RevitOutput\dbapp_error.txt", 
                    $"\nError in ApplicationInitialized: {ex}");
            }
        }
        
        private void OnDocumentOpened(object sender, DocumentOpenedEventArgs e)
        {
            try
            {
                File.AppendAllText(@"C:\Temp\RevitOutput\dbapp_started.txt", 
                    $"\nDocument opened: {e.Document.Title}");
                    
                // Run automation on opened document
                RunAutomation(e.Document);
            }
            catch (Exception ex)
            {
                File.AppendAllText(@"C:\Temp\RevitOutput\dbapp_error.txt", 
                    $"\nError in DocumentOpened: {ex}");
            }
        }
        
        private void RunAutomation(Document doc)
        {
            try
            {
                string outputPath = @"C:\Temp\RevitOutput";
                List<string> createdViews = new List<string>();
                
                // Create building elements and floor plans
                using (Transaction trans = new Transaction(doc, "Create Building"))
                {
                    trans.Start();
                    
                    // Check for existing levels first
                    var existingLevels = new FilteredElementCollector(doc)
                        .OfClass(typeof(Level))
                        .Cast<Level>()
                        .ToList();
                    
                    Level level1 = existingLevels.FirstOrDefault(l => Math.Abs(l.Elevation) < 0.1);
                    if (level1 == null)
                    {
                        level1 = Level.Create(doc, 0);
                        level1.Name = "Ground Floor";
                    }
                    
                    Level level2 = existingLevels.FirstOrDefault(l => Math.Abs(l.Elevation - 10) < 0.1);
                    if (level2 == null)
                    {
                        level2 = Level.Create(doc, 10);
                        level2.Name = "First Floor";
                    }
                    
                    // Get wall type
                    WallType wallType = new FilteredElementCollector(doc)
                        .OfClass(typeof(WallType))
                        .FirstElement() as WallType;
                    
                    if (wallType != null)
                    {
                        // Create walls on Level 1
                        XYZ[] corners = new XYZ[]
                        {
                            new XYZ(0, 0, 0),
                            new XYZ(30, 0, 0),
                            new XYZ(30, 20, 0),
                            new XYZ(0, 20, 0)
                        };
                        
                        for (int i = 0; i < 4; i++)
                        {
                            Line line = Line.CreateBound(corners[i], corners[(i + 1) % 4]);
                            Wall.Create(doc, line, wallType.Id, level1.Id, 10, 0, false, false);
                        }
                        
                        // Create internal walls
                        Line internalWall1 = Line.CreateBound(new XYZ(15, 0, 0), new XYZ(15, 20, 0));
                        Wall.Create(doc, internalWall1, wallType.Id, level1.Id, 10, 0, false, false);
                        
                        Line internalWall2 = Line.CreateBound(new XYZ(0, 10, 0), new XYZ(15, 10, 0));
                        Wall.Create(doc, internalWall2, wallType.Id, level1.Id, 10, 0, false, false);
                    }
                    
                    // Create floor plan views
                    ViewFamilyType viewFamilyType = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewFamilyType))
                        .Cast<ViewFamilyType>()
                        .FirstOrDefault(x => x.ViewFamily == ViewFamily.FloorPlan);
                    
                    if (viewFamilyType != null)
                    {
                        // Check if floor plans already exist
                        var existingPlans = new FilteredElementCollector(doc)
                            .OfClass(typeof(ViewPlan))
                            .Cast<ViewPlan>()
                            .Where(v => !v.IsTemplate)
                            .ToList();
                        
                        if (!existingPlans.Any(p => p.GenLevel.Id == level1.Id))
                        {
                            ViewPlan floorPlan1 = ViewPlan.Create(doc, viewFamilyType.Id, level1.Id);
                            floorPlan1.Name = "Ground Floor Plan";
                            createdViews.Add(floorPlan1.Name);
                        }
                        
                        if (!existingPlans.Any(p => p.GenLevel.Id == level2.Id))
                        {
                            ViewPlan floorPlan2 = ViewPlan.Create(doc, viewFamilyType.Id, level2.Id);
                            floorPlan2.Name = "First Floor Plan";
                            createdViews.Add(floorPlan2.Name);
                        }
                    }
                    
                    trans.Commit();
                }
                
                // Export views to PDF
                using (Transaction trans = new Transaction(doc, "Export Views"))
                {
                    trans.Start();
                    
                    // Get all floor plan views
                    var floorPlans = new FilteredElementCollector(doc)
                        .OfClass(typeof(ViewPlan))
                        .Cast<ViewPlan>()
                        .Where(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan)
                        .ToList();
                    
                    if (floorPlans.Any())
                    {
                        // Export views as DWG (more universal than DWF)
                        DWGExportOptions dwgOptions = new DWGExportOptions();
                        dwgOptions.MergedViews = true;
                        dwgOptions.FileVersion = ACADVersion.Default;
                        
                        var viewIds = floorPlans.Select(v => v.Id).ToList();
                        doc.Export(outputPath, "FloorPlans", viewIds, dwgOptions);
                        
                        File.WriteAllText(Path.Combine(outputPath, "exported_views.txt"),
                            $"Exported {floorPlans.Count} floor plan views at {DateTime.Now}\n" +
                            string.Join("\n", floorPlans.Select(v => $"- {v.Name}")));
                    }
                    
                    // Also export as images
                    ImageExportOptions imgOptions = new ImageExportOptions();
                    imgOptions.FilePath = Path.Combine(outputPath, "FloorPlan");
                    imgOptions.FitDirection = FitDirectionType.Horizontal;
                    imgOptions.ZoomType = ZoomFitType.FitToPage;
                    imgOptions.ImageResolution = ImageResolution.DPI_150;
                    imgOptions.ExportRange = ExportRange.SetOfViews;
                    
                    foreach (var plan in floorPlans)
                    {
                        imgOptions.SetViewsAndSheets(new List<ElementId> { plan.Id });
                        imgOptions.FilePath = Path.Combine(outputPath, $"FloorPlan_{plan.Name.Replace(" ", "_")}");
                        doc.ExportImage(imgOptions);
                    }
                    
                    trans.Commit();
                }
                
                // Save the document
                string savePath = Path.Combine(outputPath, "automated_output.rvt");
                SaveAsOptions saveOpts = new SaveAsOptions { OverwriteExistingFile = true };
                doc.SaveAs(savePath, saveOpts);
                
                File.WriteAllText(Path.Combine(outputPath, "automation_success.txt"), 
                    $"Created building with {createdViews.Count} floor plans at {DateTime.Now}");
                
                File.WriteAllText(Path.Combine(outputPath, "AUTOMATION_COMPLETE.txt"), 
                    $"Automation completed at {DateTime.Now}\nCreated views:\n{string.Join("\n", createdViews)}");
            }
            catch (Exception ex)
            {
                File.WriteAllText(@"C:\Temp\RevitOutput\automation_error.txt", ex.ToString());
            }
        }
        
        public ExternalDBApplicationResult OnShutdown(ControlledApplication app)
        {
            return ExternalDBApplicationResult.Succeeded;
        }
    }
}