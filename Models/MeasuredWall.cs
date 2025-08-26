using System;
using Autodesk.Revit.DB;

namespace AsBuilt.Models
{
    public class MeasuredWall
    {
        public string Id { get; set; }
        public XYZ StartPoint { get; set; }
        public XYZ EndPoint { get; set; }
        public double Thickness { get; set; }
        public double Height { get; set; }
        public WallType WallType { get; set; }
        public Wall RevitWall { get; set; }
        
        public double Length 
        { 
            get 
            { 
                return StartPoint.DistanceTo(EndPoint); 
            } 
        }

        public XYZ Direction
        {
            get
            {
                return (EndPoint - StartPoint).Normalize();
            }
        }

        public XYZ Normal
        {
            get
            {
                XYZ dir = Direction;
                return new XYZ(-dir.Y, dir.X, 0).Normalize();
            }
        }

        public bool IsConnectedTo(MeasuredWall other, double tolerance = 0.1)
        {
            return StartPoint.IsAlmostEqualTo(other.StartPoint, tolerance) ||
                   StartPoint.IsAlmostEqualTo(other.EndPoint, tolerance) ||
                   EndPoint.IsAlmostEqualTo(other.StartPoint, tolerance) ||
                   EndPoint.IsAlmostEqualTo(other.EndPoint, tolerance);
        }

        public double AngleTo(MeasuredWall other)
        {
            double dotProduct = Direction.DotProduct(other.Direction);
            return Math.Acos(Math.Min(1.0, Math.Max(-1.0, dotProduct)));
        }

        public bool IsPerpendicularTo(MeasuredWall other, double toleranceDegrees = 1.0)
        {
            double angle = AngleTo(other) * 180.0 / Math.PI;
            return Math.Abs(angle - 90.0) < toleranceDegrees || 
                   Math.Abs(angle - 270.0) < toleranceDegrees;
        }

        public bool IsParallelTo(MeasuredWall other, double toleranceDegrees = 1.0)
        {
            double angle = AngleTo(other) * 180.0 / Math.PI;
            return Math.Abs(angle) < toleranceDegrees || 
                   Math.Abs(angle - 180.0) < toleranceDegrees;
        }
    }
}