namespace WormholeDrive.Rules;

/// <summary>How each plate of a Prototech drive opens, by its model. Written by tools/content/drives/plugin_tables.py while the content is made: not by hand.</summary>
public static class PlateTable
{
    public static readonly IReadOnlyDictionary<Guid, PlateWay> Ways = new Dictionary<Guid, PlateWay>
    {
        // PrototechPerformance
        [new("9d7ad2d4-3607-5d43-97c4-1052b783170f")] = new(0, 0, 0.0601204, 0, 0.3), // CowlLeft
        [new("1dc2cfdd-0fd3-5e73-9b86-230bab7f05b5")] = new(0, 0, 0.0601204, 0, 0.3), // CowlRight
        [new("e5dbd4d6-77da-5e09-a48c-3d31ad03467a")] = new(6, 0, 0, 0), // ScoopLeft
        [new("fdac9317-847e-5b87-bc9c-02e55541ab5d")] = new(6, 0, 0, 0), // ScoopRight
        [new("18180aef-eb5f-5fe0-a9c5-0f40e56f7ffe")] = new(6.4, 0, 0, 0), // FlapLeft
        [new("2b1bd9f5-0362-58bb-890a-93330066c573")] = new(6.4, 0, 0, 0), // FlapRight
        [new("87170990-b8b2-5bab-a263-08012d5f6e83")] = new(0, 0, 0.0601297, 0, 0.3), // SillLeft
        [new("cd0f077f-c535-55c6-a0e0-2d75fffa25e1")] = new(0, 0, 0.0601297, 0, 0.3), // SillRight
        [new("abcf28b3-6cec-575b-bafe-ff9505f1eb7f")] = new(4.2, 0, 0, 0), // SkirtLeft
        [new("47baeed2-6bef-5a11-9fcd-b9561b9e267d")] = new(4.2, 0, 0, 0), // SkirtRight
        [new("71455130-7489-5c22-86a4-abac03aef0d1")] = new(0, 0.024, 0, 0), // BladeLeft
        [new("83dfa6c7-1254-5aac-b325-66e40da09d1c")] = new(0, 0.024, 0, 0), // BladeRight
        // PrototechIndustrial
        [new("09d16679-3830-55be-bf29-3b981be97936")] = new(0, 0, 0.42, 0, 0), // DoorLeft
        [new("060b96f4-6c6e-5f4d-9297-d4da305bb5af")] = new(0, 0, 0.42, 0, 0), // DoorRight
        [new("96432e78-ee3d-5abf-9260-b6b9c3e17739")] = new(0, 0, 0.42, 0, 0), // GateLeft
        [new("1ded4ba4-715d-5f00-bd7b-516cb2be31a8")] = new(0, 0, 0.42, 0, 0), // GateRight
        [new("d7ca2b6e-b30e-5141-a742-6c264e1a3841")] = new(4.4, 0, 0, 0), // FlankLeft
        [new("24252bcf-119e-5d1d-bac3-526890253450")] = new(4.4, 0, 0, 0), // FlankRight
        [new("5f4e8308-2394-5fe9-bfc3-ec66839eafab")] = new(4.4, 0, 0, 0), // WingLeft
        [new("58cf858e-1302-5bc0-ba97-be5e3d424dce")] = new(4.4, 0, 0, 0), // WingRight
        // PrototechMilitary
        [new("d4539363-59e0-573d-a6fc-5f919b076ae3")] = new(0, 0.125, 0.06, -4.2), // JawUp
        [new("e68658ab-ccbe-5835-9355-fc69120bfa42")] = new(0, 0.125, 0.06, 4.2), // JawLow
        [new("50a280e4-e7c9-5d39-adfb-ec0379e2d6fb")] = new(0, 0.16, 0, -3), // FangUp
        [new("897a4aa4-c6e5-53be-b710-7fcf9af45594")] = new(0, 0.16, 0, 3), // FangLow
        [new("cfc8eb14-9388-5441-8f7e-8669b4e11d86")] = new(0, 0.17, -0.05, 0), // BrowUp
        [new("fe6e2217-24df-536f-9a64-4a659532bcb9")] = new(0, 0.17, -0.05, 0), // BrowLow
        [new("7078a4fc-a217-5696-a0d3-446da30ad9ff")] = new(0, 0.16, 0.1, 0), // SlipUp
        [new("23f42714-f147-53c1-8e5a-7ce90bd96e18")] = new(0, 0.16, 0.1, 0), // SlipLow
        [new("883c4b01-de59-56e0-bcdb-102e0ed61b72")] = new(-10, 0, 0, 0), // Corner
        [new("c9e1276e-9662-5d6a-95e7-5c2c39e47852")] = new(8, 0, 0, 0), // HeelUp
        [new("b0b375de-2786-5d88-b84b-e07a540e8240")] = new(5, 0, 0, 0), // Toe
        [new("37a2f11a-a5be-5fd7-aea4-2eae1bbf015f")] = new(8, 0, 0, 0), // HeelLow
        [new("7838b8e7-74bc-5fcd-855d-2f2d97a2bbcf")] = new(4.1, 0, 0, 0), // SpineFront
        [new("06e654ac-dbe1-5544-96bd-4e0751e36f65")] = new(4.1, 0, 0, 0), // SpineMiddle
        [new("d5e000b1-3224-50f5-8fa8-743f80daf0e2")] = new(4.1, 0, 0, 0), // SpineBack
        // StationVessel
        [new("56b4608d-646a-5af7-8a75-1ec8920cd53d")] = new(0, 0.4, 0, 0), // PlateVesper
        [new("c878ed16-6f1a-5ba2-81cb-76d41309b018")] = new(0, 0.45, 0, 0), // PlateHalberd
        [new("9ce4fa25-c1b7-5116-8e64-343e384b164c")] = new(0, 0.43, 0, 0), // PlateKarrow
        [new("3ab43d88-4858-5634-9f97-37aec0301dbf")] = new(0, 0.47, 0, 0), // PlateSeven
        [new("d4b4ef60-9cfe-536e-9b26-1040f67d8245")] = new(0, 0.47, 0, 0), // PlateTony
        [new("cf03ec95-c5dc-59b7-9c3c-21b3a5b58d52")] = new(0, 0.4, 0, 0), // PlateRuns
        [new("c2e73469-2bb7-5ac9-a821-25cb3b45d2a5")] = new(0, 0.45, 0, 0), // PlateFused
        [new("2375c63b-6b47-5f23-8158-fc0dbf33409b")] = new(0, 0.43, 0, 0), // PlatePulls
        [new("b1b11c02-a964-599e-9bc1-86924681fcfe")] = new(0, 0.43, 0, 0), // PlatePearl
        [new("f6607e63-e229-5082-a41b-e6f919822af8")] = new(0, 0.43, 0, 0), // PlateWhite
        [new("965a02a6-71c0-5e3c-916a-c9ae0e774eb0")] = new(0, 0.42, 0, 0), // PlateGrey
        [new("a159ff64-4db7-5912-b73b-20d992febc6a")] = new(0, 0.46, 0, 0), // PlateOrange
        [new("86be8d45-6aaf-557a-bd0b-66e80fd0b3f4")] = new(0, 0.22, 0, 0), // Slide
        [new("bb33e3ca-2e4e-526d-8394-0de60e9cab1c")] = new(0, 0.2, 0, 0), // Front
        [new("c95596bf-752d-5c52-8b5d-f0492d4d05e7")] = new(0, 0.18, 0, 0), // Pole
    };
}
