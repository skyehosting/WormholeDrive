namespace WormholeDrive.Rules;

/// <summary>The drives: the first three (for any ship, for small ships, for stations), and those with models of our own. New ones go to the end. Which are for stations: <see cref="StationDrives"/>.</summary>
public enum DriveSize { Large, Small, Station, Performance, Industrial, Military, PrototechPerformance, PrototechIndustrial, PrototechMilitary, StationCage, StationVessel, StationWall }
