namespace Me7Vars.Core.Output;

/// <summary>A logging set similar to VolvoTools' s60r.ecu, with short comments like the sample.</summary>
public sealed class DefaultLoggingSet : ILoggingSetProvider
{
    public IReadOnlyList<LoggingVariable> Default { get; } = new (string Name, string Comment)[]
    {
        ("wped_w", "Pedal Position"), ("nmot_w", "Engine Speed"), ("vfzg_w", "Vehicle Speed"),
        ("ps_w", "Manifold Pressure"), ("pvdkds_w", "Actual Boost Pressure"), ("plsol_w", "Desired Boost Pressure"),
        ("pu_w", "Ambient Pressure"),
        ("lamsoni_w", "Lambda Actual Value"), ("lamsons_w", "Lambda Target Value"), ("lambts_w", "Lambda BTS Value"),
        ("lamfa_w", "Lambda LAMFA Value"), ("lditv_w", "Boost PID I-Result"), ("ldtvm", "Boost Controller Duty Cycle"),
        ("rl_w", "Actual Load"), ("rlsol_w", "Requested Load"), ("rlmax_w", "Max Load"),
        ("miopt_w", "Optimum Indicated Torque"), ("mifa_w", "Desired Engine Torque"), ("mibas_w", "Base Torque"),
        ("zwout", "Ignition Angle Output"), ("zwist", "Actual Ignition Angle"), ("zwbas", "Base Ignition Angle"),
        ("mshfm_w", "Mass Air Flow"), ("ml_w", "Air Mass Flow (filtered)"), ("uhfm_w", "MAF Voltage"),
        ("tevfa_w", "Injection Time (FKKVS axis)"), ("te_w", "Effective Injection Time"),
        ("fr_w", "Lambda Control (Fuel Trim)"), ("wdkba", "Throttle Angle"),
        ("tabgm_w", "Modelled EGT"), ("tans", "Intake Air Temperature"), ("tmot", "Coolant Temperature"),
        ("ub", "Battery Voltage"), ("wkrma", "Average Knock Retard"),
    }
    .Concat(Enumerable.Range(0, 5).Select(i => ($"dwkrz_{i}_A", $"Cylinder {i + 1} Knock Retard")))
    .Select(x => new LoggingVariable(x.Item1, x.Item2))
    .ToList();
}
