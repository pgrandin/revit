using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using AsBuilt.Models;

namespace AsBuilt.Services
{
    public class OpeningBuilder
    {
        private readonly Document _doc;
        private FamilySymbol _doorSymbol;
        private FamilySymbol _windowSymbol;

        public OpeningBuilder(Document doc)
        {
            _doc = doc;
            LoadFamilySymbols();
        }

        private void LoadFamilySymbols()
        {
            // Get door family symbol
            _doorSymbol = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_Doors)
                .Cast<FamilySymbol>()
                .FirstOrDefault();

            // Get window family symbol
            _windowSymbol = new FilteredElementCollector(_doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_Windows)
                .Cast<FamilySymbol>()
                .FirstOrDefault();
        }

        public void AddOpenings(Wall wall, List<OpeningData> openings)
        {
            foreach (var openingData in openings)
            {
                try
                {
                    switch (openingData.Type.ToLower())
                    {
                        case "door":
                            AddDoor(wall, openingData);
                            break;
                        case "window":
                            AddWindow(wall, openingData);
                            break;
                        case "opening":
                            AddWallOpening(wall, openingData);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    // Log error but continue with other openings
                    TaskDialog.Show("Opening Creation Warning", 
                        $"Failed to create {openingData.Type} at offset {openingData.Offset}: {ex.Message}");
                }
            }
        }

        private void AddDoor(Wall wall, OpeningData openingData)
        {
            if (_doorSymbol == null)
            {
                // Create basic opening if no door family available
                AddWallOpening(wall, openingData);
                return;
            }

            // Activate the symbol if needed
            if (!_doorSymbol.IsActive)
            {
                _doorSymbol.Activate();
            }

            // Get wall location and direction
            LocationCurve wallLocation = wall.Location as LocationCurve;
            if (wallLocation == null) return;

            Line wallLine = wallLocation.Curve as Line;
            if (wallLine == null) return;

            // Calculate insertion point
            XYZ wallStart = wallLine.GetEndPoint(0);
            XYZ wallEnd = wallLine.GetEndPoint(1);
            XYZ wallDirection = (wallEnd - wallStart).Normalize();
            
            double offsetDistance = openingData.Offset + (openingData.Width / 2.0);
            XYZ insertionPoint = wallStart + (wallDirection * offsetDistance);
            
            // Get the level
            Level level = _doc.GetElement(wall.LevelId) as Level;
            insertionPoint = new XYZ(insertionPoint.X, insertionPoint.Y, level.Elevation + openingData.Sill);

            // Create door instance
            FamilyInstance door = _doc.Create.NewFamilyInstance(
                insertionPoint, 
                _doorSymbol, 
                wall, 
                level, 
                StructuralType.NonStructural);

            // Set door dimensions if possible
            SetInstanceDimensions(door, openingData.Width, openingData.Height);
        }

        private void AddWindow(Wall wall, OpeningData openingData)
        {
            if (_windowSymbol == null)
            {
                // Create basic opening if no window family available
                AddWallOpening(wall, openingData);
                return;
            }

            // Activate the symbol if needed
            if (!_windowSymbol.IsActive)
            {
                _windowSymbol.Activate();
            }

            // Get wall location and direction
            LocationCurve wallLocation = wall.Location as LocationCurve;
            if (wallLocation == null) return;

            Line wallLine = wallLocation.Curve as Line;
            if (wallLine == null) return;

            // Calculate insertion point
            XYZ wallStart = wallLine.GetEndPoint(0);
            XYZ wallEnd = wallLine.GetEndPoint(1);
            XYZ wallDirection = (wallEnd - wallStart).Normalize();
            
            double offsetDistance = openingData.Offset + (openingData.Width / 2.0);
            XYZ insertionPoint = wallStart + (wallDirection * offsetDistance);
            
            // Get the level and add sill height
            Level level = _doc.GetElement(wall.LevelId) as Level;
            
            // Create window instance
            FamilyInstance window = _doc.Create.NewFamilyInstance(
                insertionPoint, 
                _windowSymbol, 
                wall, 
                level, 
                StructuralType.NonStructural);

            // Set window dimensions and sill height
            SetInstanceDimensions(window, openingData.Width, openingData.Height);
            SetSillHeight(window, openingData.Sill);
        }

        private void AddWallOpening(Wall wall, OpeningData openingData)
        {
            // Get wall location
            LocationCurve wallLocation = wall.Location as LocationCurve;
            if (wallLocation == null) return;

            Line wallLine = wallLocation.Curve as Line;
            if (wallLine == null) return;

            // Calculate opening points
            XYZ wallStart = wallLine.GetEndPoint(0);
            XYZ wallEnd = wallLine.GetEndPoint(1);
            XYZ wallDirection = (wallEnd - wallStart).Normalize();

            // Calculate start and end points of opening along wall
            XYZ openingStart = wallStart + (wallDirection * openingData.Offset);
            XYZ openingEnd = wallStart + (wallDirection * (openingData.Offset + openingData.Width));

            // Get level elevation
            Level level = _doc.GetElement(wall.LevelId) as Level;
            double bottomElevation = level.Elevation + openingData.Sill;
            double topElevation = bottomElevation + openingData.Height;

            // Create opening points
            XYZ bottomStart = new XYZ(openingStart.X, openingStart.Y, bottomElevation);
            XYZ bottomEnd = new XYZ(openingEnd.X, openingEnd.Y, bottomElevation);
            XYZ topStart = new XYZ(openingStart.X, openingStart.Y, topElevation);
            XYZ topEnd = new XYZ(openingEnd.X, openingEnd.Y, topElevation);

            // Create rectangular opening
            _doc.Create.NewOpening(wall, bottomStart, topEnd);
        }

        private void SetInstanceDimensions(FamilyInstance instance, double width, double height)
        {
            // Try to set width parameter
            Parameter widthParam = instance.LookupParameter("Width") ?? 
                                  instance.LookupParameter("width") ??
                                  instance.get_Parameter(BuiltInParameter.DOOR_WIDTH) ??
                                  instance.get_Parameter(BuiltInParameter.WINDOW_WIDTH);
            
            if (widthParam != null && !widthParam.IsReadOnly)
            {
                widthParam.Set(width);
            }

            // Try to set height parameter
            Parameter heightParam = instance.LookupParameter("Height") ?? 
                                   instance.LookupParameter("height") ??
                                   instance.get_Parameter(BuiltInParameter.DOOR_HEIGHT) ??
                                   instance.get_Parameter(BuiltInParameter.WINDOW_HEIGHT);
            
            if (heightParam != null && !heightParam.IsReadOnly)
            {
                heightParam.Set(height);
            }
        }

        private void SetSillHeight(FamilyInstance window, double sillHeight)
        {
            Parameter sillParam = window.get_Parameter(BuiltInParameter.INSTANCE_SILL_HEIGHT_PARAM);
            if (sillParam != null && !sillParam.IsReadOnly)
            {
                sillParam.Set(sillHeight);
            }
        }
    }
}