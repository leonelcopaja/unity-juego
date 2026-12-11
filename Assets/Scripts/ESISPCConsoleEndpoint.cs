using System;
using UnityEngine;

[Serializable]
public sealed class ESISPCConsoleEndpoint
{
    private static readonly string[] FloorWords = { "PRIMERO", "SEGUNDO", "TERCERO" };
    private static readonly string[] LabWords = { "PRIMERO", "SEGUNDO" };
    private static readonly string[] RowWords = { "DELANTE", "MITAD", "ATRAS" };
    private static readonly string[] ColumnWords = { "IZQUIERDA", "MEDIO", "DERECHA" };

    public Transform Workstation { get; }
    public Transform Screen { get; }
    public int FloorNumber { get; }
    public int LabNumber { get; }
    public int RowIndex { get; }
    public int ColumnIndex { get; }
    public int TargetIndex { get; private set; } = -1;
    public string ExpectedAddress { get; private set; } = string.Empty;
    public string ConfiguredAddress { get; private set; } = string.Empty;
    public bool IsConfigured => ConfiguredAddress == ExpectedAddress && ExpectedAddress.Length > 0;

    public string CipherLocation =>
        $"{FloorWords[FloorNumber - 1]}, {LabWords[LabNumber - 1]}, " +
        $"{RowWords[RowIndex]} {ColumnWords[ColumnIndex]}";

    public ESISPCConsoleEndpoint(
        Transform workstation,
        Transform screen,
        int floorNumber,
        int labNumber,
        int rowIndex,
        int columnIndex)
    {
        Workstation = workstation;
        Screen = screen;
        FloorNumber = floorNumber;
        LabNumber = labNumber;
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
    }

    public void BeginRun(int targetIndex, int lastOctet)
    {
        TargetIndex = targetIndex;
        ExpectedAddress = "192.168.0." + lastOctet;
        ConfiguredAddress = string.Empty;
    }

    public bool TryConfigureAddress(string address)
    {
        if (!string.Equals(address, ExpectedAddress, StringComparison.OrdinalIgnoreCase))
            return false;

        ConfiguredAddress = ExpectedAddress;
        return true;
    }
}
