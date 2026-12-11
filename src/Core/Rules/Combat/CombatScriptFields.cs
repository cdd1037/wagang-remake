using System;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class CombatEngine
{
    internal void RefreshClass(DeployedUnit data,ReadOnlySpan<byte> cls)
    {
        var u = units[data.BattleId];
        u.Deployment = data;
        u.ClassRange = cls[1];
        cls.Slice(2,7).CopyTo(u.Growth);
    }

    internal int? ScriptField(int person,int f)
    {
        var u = units[person];
        return f switch
        {
            >= 2 and <= 6 => u.Stats[f-2], 7 => u.BaseHealth, 8 => u.BaseMagic,
            >= 9 and <= 13 => u.Raw[f-9], 18 => u.Level, 19 => u.Experience,
            20 or 23 or 26 => (byte)u.Gear.Id((f-20)/3),
            21 or 24 => u.Gear.Id((f-21)/3) < 0 ? 255 : u.Gear.Level((f-21)/3),
            22 or 25 => u.Gear.Experience((f-22)/3), _ => null
        };
    }

    // 0x78 copies between the EV register and one base or current field without recalculating its partner.
    internal void TransferVital(int person,int field,int value)
    {
        var unit = units[person];
        switch (field)
        {
            case 7: unit.BaseHealth = value; break;
            case 8: unit.BaseMagic = (byte)value; break;
            case 33: unit.Health = Math.Max(0,value); break;
            case 34: unit.Magic = (byte)value; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    internal bool SetScriptField(int person,int f,int v)
    {
        var u = units[person];
        switch (f)
        {
            case >= 2 and <= 6: u.Stats[f-2] = v; break;
            case 7: u.BaseHealth = v; u.Health = Math.Min(u.Health,u.MaxHealth); break;
            case 8: u.BaseMagic = v; u.Magic = Math.Min(u.Magic,u.MaxMagic); break;
            case >= 9 and <= 13: u.Raw[f-9] = v; break;
            case 18: u.Level = Math.Clamp(v,1,70); break;
            case 19: u.Experience = v; break;
            case >= 20 and <= 26:
                u.Gear.SetScriptField(f-20,v);
                if (f == 26)
                {
                    u.Health = Math.Min(u.Health,u.MaxHealth);
                    u.Magic = Math.Min(u.Magic,u.MaxMagic);
                }
                break;
            default: return false;
        }
        return true;
    }
}
