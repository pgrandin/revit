using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using AsBuilt.Models;

namespace AsBuilt.Services
{
    public class WallBuilder
    {
        private readonly Document _doc;
        private readonly MaterialService _materialService;

        public WallBuilder(Document doc, MaterialService materialService)
        {
            _doc = doc;
            _materialService = materialService;
        }

        public Wall CreateWall(WallData wallData, Level baseLevel, double floorToFloor)
        {
            try
            {
                // Get wall type based on material
                WallType wallType = _materialService.GetWallType(wallData.Material);
                if (wallType == null)
                {
                    throw new InvalidOperationException($"Wall type not found for material: {wallData.Material}");
                }

                // Create line for wall
                XYZ startPoint = new XYZ(wallData.Start[0], wallData.Start[1], 0);
                XYZ endPoint = new XYZ(wallData.End[0], wallData.End[1], 0);
                Line wallLine = Line.CreateBound(startPoint, endPoint);

                // Create wall
                Wall wall = Wall.Create(_doc, wallLine, wallType.Id, baseLevel.Id, 
                    wallData.Height, 0, false, false);

                // Set wall properties
                SetWallProperties(wall, wallData);

                return wall;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    $"Failed to create wall {wallData.Id}: {ex.Message}", ex);
            }
        }

        private void SetWallProperties(Wall wall, WallData wallData)
        {
            // Set location line to exterior face for exterior walls
            if (wallData.Type == "exterior")
            {
                Parameter locLineParam = wall.get_Parameter(BuiltInParameter.WALL_KEY_REF_PARAM);
                if (locLineParam != null && !locLineParam.IsReadOnly)
                {
                    locLineParam.Set((int)WallLocationLine.FinishFaceExterior);
                }
            }

            // Add wall ID as comment
            Parameter commentParam = wall.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
            if (commentParam != null && !commentParam.IsReadOnly)
            {
                commentParam.Set(wallData.Id);
            }

            // Set structural usage if applicable
            if (wallData.Type == "exterior" || wallData.Material.Contains("concrete"))
            {
                Parameter structParam = wall.get_Parameter(BuiltInParameter.WALL_STRUCTURAL_SIGNIFICANT);
                if (structParam != null && !structParam.IsReadOnly)
                {
                    structParam.Set(1); // Set as structural
                }
            }
        }

        public List<Wall> CreateConnectedWalls(List<WallData> wallDataList, Level baseLevel, double floorToFloor)
        {
            List<Wall> createdWalls = new List<Wall>();
            
            foreach (var wallData in wallDataList)
            {
                Wall wall = CreateWall(wallData, baseLevel, floorToFloor);
                if (wall != null)
                {
                    createdWalls.Add(wall);
                }
            }

            // Join walls at corners
            JoinWalls(createdWalls);

            return createdWalls;
        }

        private void JoinWalls(List<Wall> walls)
        {
            for (int i = 0; i < walls.Count; i++)
            {
                for (int j = i + 1; j < walls.Count; j++)
                {
                    try
                    {
                        LocationCurve locCurve1 = walls[i].Location as LocationCurve;
                        LocationCurve locCurve2 = walls[j].Location as LocationCurve;

                        if (locCurve1 != null && locCurve2 != null)
                        {
                            Curve curve1 = locCurve1.Curve;
                            Curve curve2 = locCurve2.Curve;

                            // Check if walls share an endpoint
                            XYZ[] endpoints1 = { curve1.GetEndPoint(0), curve1.GetEndPoint(1) };
                            XYZ[] endpoints2 = { curve2.GetEndPoint(0), curve2.GetEndPoint(1) };

                            foreach (var pt1 in endpoints1)
                            {
                                foreach (var pt2 in endpoints2)
                                {
                                    if (pt1.IsAlmostEqualTo(pt2, 0.01))
                                    {
                                        // Try to join walls
                                        try
                                        {
                                            JoinGeometryUtils.JoinGeometry(_doc, walls[i], walls[j]);
                                        }
                                        catch
                                        {
                                            // Joining failed, but continue
                                        }
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                        // Continue even if joining fails
                    }
                }
            }
        }
    }
}