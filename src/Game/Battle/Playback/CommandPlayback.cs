using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private static readonly int[] FormationEffects = [8,0x19,0x1a,0x1b,0x17,0x21,0x11,10];

    internal async Task ShowCast(BattleActor caster, StrategyCast cast, BattleActor target, Action<BattleActor> focus,
        Func<int,Task> changeWeather)
    {
        presenting = true;
        try
        {
            var pass = cast.First;
            await ShowCastPass(caster,cast,pass,target,focus,changeWeather);
            if (session!.BeginRepeat(cast) is {} second)
            {
                staged.Clear();
                focus(caster);
                pass = second;
                await ShowCastPass(caster,cast,pass,target,focus,changeWeather);
            }
            if (!CellVisible(caster.Position)) focus(caster);
            var award = session.CasterAward(cast);
            int paid = Math.Max(0,caster.MP-session.StrategyCost(caster,cast.Spell,caster.Position));
            var other = pass.SettlementOrder.LastOrDefault()?.Unit ?? target;
            await ShowGauge(caster,other,caster.Reading,Math.Min(caster.MaxHP,caster.HP+cast.AbsorbedHealth),
                Math.Min(caster.MaxMP,paid+cast.AbsorbedMagic),award.Experience,award.Weapon,longHold:true);
        }
        finally { ClearPresentation(); }
    }

    private async Task ShowCastPass(BattleActor caster,StrategyCast cast,StrategyPass pass,BattleActor target,
        Action<BattleActor> focus,Func<int,Task> changeWeather)
    {
        foreach (var impact in pass.Impacts) Stand(impact.Unit,impact.Unit.Facing);
        PlaySound(8);
        int id = effects.Engine.ByteAt(0x4866c0+cast.Spell.Id);
        var first = pass.FirstTarget ?? target;
        if (cast.Spell.FocusTargetBeforeCast) focus(first);
        // 0x421A93 selects the first 64×64 attack frame for this direction.
        AttackPose(caster,caster.Facing,0);
        await Hold(0.4);
        PlaySound(39);
        strategyTitle = cast.Spell.Name;
        try { await Hold(1.0); }
        finally { strategyTitle = null; QueueRedraw(); }
        Stand(caster,caster.Facing);
        void Impact(IEnumerable<StrategyImpact> impacts)
        {
            foreach (var result in impacts)
            {
                if (result.MarksAssassination || result.Description == "未命中") continue;
                if (result.HealthChange < 0 && cast.Spell.Id != 62) React(result.Unit,result.Unit.Facing,true);
                bool magic = cast.Spell.Id is 22 or 44 or 45 or 62;
                bool regularStatChange = cast.Spell.Id != 38 && (result.RaisedStats | result.LoweredStats) != 0;
                int amount = Math.Abs(magic ? result.MagicChange : result.HealthChange);
                if (amount > 0) damageNumbers[result.Unit] = (amount,magic ? 0x45 : 0x12,0x18);
                else if (!magic && !regularStatChange && !result.Reactivates && result.ClearedStatus == 0 && result.AppliedStatus == 0 &&
                    result.Description != "血量 +0")
                    captions[result.Unit] = (result.Description,Colors.White);
            }
        }
        if (cast.Weather is {} weather)
        {
            // Weather uses the common effect player with an empty target list.
            await Hold(0.25);
            if (weather.Changed)
            {
                PlaySound(134);
                await Hold(1.5);
                if (session!.WeatherKind != weather.Kind) await changeWeather(weather.Kind);
            }
            else await PlayEffect(0x2d,[caster],null);
        }
        else if (cast.Spell.Id == 38)
        {
            focus(first);
            await PlayEffect(id,[first],null);
            await Hold(0.2);
            foreach (var group in pass.Impacts.GroupBy(hit => hit.FormationOutcome).OrderBy(g => g.Key))
                await PlayEffect(FormationEffects[group.Key],group.Select(hit => hit.Unit),() => Impact(group));
        }
        else if (id is >= 100 and <= 103)
        {
            await PlayEffect(id,[first],null);
            await Hold(0.2);
            await PlayEffect(1+2*(id-100),pass.Impacts.Select(impact => impact.Unit),() => Impact(pass.Impacts));
        }
        else
            await PlayEffect(id,pass.Impacts.Select(impact => impact.Unit),() => Impact(pass.Impacts));
        if (pass.SettlementOrder.Length > 0) await Hold(Math.Min(1,0.25+0.25*pass.SettlementOrder.Length));
        damageNumbers.Clear();
        captions.Clear();
        foreach (var hit in pass.SettlementOrder)
        {
            if (!CellVisible(hit.Unit.Position)) focus(hit.Unit);
            int resultClip = hit switch
            {
                { Description: "未命中" } => 0x2d,
                { AppliedStatus: not 0 } => AilmentEffect(hit.AppliedStatus),
                { ClearedStatus: not 0 } or { Reactivates: true } => 0x2c,
                { RaisedStats: not 0 } or { LoweredStats: not 0 } => StrategyBuffEffect(hit),
                _ => -1
            };
            if (resultClip >= 0 && hit.HealthChange == 0 && hit.MagicChange == 0)
            {
                session!.ApplyNextStrategyImpact(cast,pass);
                EndPose(hit.Unit);
                await PlayEffect(resultClip,[hit.Unit],null);
                // 0x422D51 holds for eight 50 ms beats after a result without a gauge change.
                await Hold(0.4);
                continue;
            }
            if (resultClip >= 0)
            {
                if (hit.AppliedStatus != 0) presented[hit.Unit].Status = hit.Unit.Status | hit.AppliedStatus;
                await PlayEffect(resultClip,[hit.Unit],null);
            }
            var before = hit.Unit.Reading;
            int hp = Math.Clamp(before.HP+hit.HealthChange,0,before.MaxHP);
            int mp = Math.Clamp(before.MP+hit.MagicChange,0,before.MaxMP);
            int armor = session!.StrategyArmorAward(cast,hit);
            await ShowGauge(hit.Unit,caster,before,hp,mp,armor:armor,longHold:session.StrategyArea(caster,cast.Spell) == 0);
            session.ApplyNextStrategyImpact(cast,pass);
            if (presented.Find(hit.Unit) is {} frame) frame.Status = null;
            var after = hit.Unit.Reading;
            if (hit.BunHealing > 0)
                presented[hit.Unit].Health = (hp,after.MaxHP);
            EndPose(hit.Unit);
            await ShowGrowthReports(hit.Unit,before,after);
            if (hit.BunHealing > 0)
            {
                await ShowAutomaticBun(hit.Unit,after with { HP = hp, MP = mp },hit.BunHealing);
                presented[hit.Unit].Health = null;
            }
        }
    }

    internal async Task ShowItem(BattleActor user, BattleActor target, int id, int type, string outcome,
        (int HP,int MP,int Level,int Sprite) before,Action focusTarget,Action? settle = null)
    {
        presenting = true;
        if (type == 76) promoting = (target,before.Sprite);
        try
        {
            await PlayItemUse(user,target,id,focusTarget);
            int effect = type switch { >=65 and <=69 => 44, 70 or 71 => 34, 72 => 35, 73 => 36, 74 => 37, _ => -1 };
            if (effect >= 0) await PlayEffect(effect,[target],null);
            if (settle != null && type is 63 or 64)
            {
                int amount = session!.ItemValue(id);
                int hp = type == 63 ? amount == 255 ? target.MaxHP : Math.Min(target.MaxHP,before.HP+amount) : before.HP;
                int mp = type == 64 ? amount == 255 ? target.MaxMP : Math.Min(target.MaxMP,before.MP+amount) : before.MP;
                if ((hp,mp) != (before.HP,before.MP))
                    await ShowGauge(target,user,before.HP,before.MP,hp,mp);
                return;
            }
            if (settle != null)
            {
                var apply = settle;
                settle = null;
                apply();
            }
            if (type == 69)
            {
                await ScriptAction(target,11,false,false);
                await ScriptAction(target,7,false,false);
            }
            else if (type == 75)
                await ShowLevelUps(target,before.Level,target.Level);
            else if (type == 76)
            {
                await ScriptAction(target,11,false,false);
                PlaySound(33);
                for (int tick = 0; tick < 16; tick++)
                {
                    staged[target] = new(UnitSheet.Special,4,false,Tone:tick/2+1);
                    await Hold(0.05);
                }
                promoting = null;
                PlaySound(12);
                for (int tick = 0; tick < 16; tick++)
                {
                    staged[target] = new(UnitSheet.Special,4,false,Tone:(16-tick)/2);
                    await Hold(0.05);
                }
            }
            else if ((before.HP,before.MP) != (target.HP,target.MP))
                await ShowGauge(target,user,before.HP,before.MP,target.HP,target.MP);
            else
            {
                captions[target] = (outcome,Colors.LightGreen);
                await Hold(0.5);
            }
        }
        finally { settle?.Invoke(); ClearPresentation(); }
    }

    private async Task ShowAutomaticBun(BattleActor unit,CombatReading before,int healing)
    {
        await PlayItemUse(unit,unit,CampaignSession.BunItem);
        await ShowGauge(unit,unit,before,before.HP+healing,before.MP,longHold:true);
        staged.Remove(unit);
    }

    private async Task PlayItemUse(BattleActor user,BattleActor target,int id,Action? focusTarget = null)
    {
        Stand(user,PresentedFacing(user));
        itemPicture = effects.Item(id);
        itemOrigin = Pixel(PresentedPosition(user))+new Vector2(8,0);
        itemAlpha = 1;
        await Hold(0.25);
        PlaySound(41);
        staged[user] = new(UnitSheet.Special,4,false);
        itemOrigin.Y -= 16;
        await Hold(0.5);
        Stand(user,PresentedFacing(user));
        focusTarget?.Invoke();
        itemOrigin = Pixel(PresentedPosition(target))+new Vector2(8,0);
        for (int i=0; i<16; i++)
        {
            itemAlpha = 1-i/16f;
            await Hold(0.05);
        }
        itemPicture = null;
    }

    private async Task RaiseItemIcon(BattleActor unit,int firstOffset,int step,int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            itemOrigin = Pixel(PresentedPosition(unit))+new Vector2(8,7-firstOffset-step*tick);
            await Hold(0.05);
        }
        await Hold(0.25);
    }

    internal async Task ShowHandover(BattleActor giver,BattleActor recipient,int id,Action focusTarget)
    {
        presenting = true;
        try
        {
            React(giver,giver.Facing,false);
            itemPicture = effects.Item(id);
            itemAlpha = 1;
            await RaiseItemIcon(giver,8,8,3);
            Stand(giver,giver.Facing);
            focusTarget();
            PlaySound(14);
            await RaiseItemIcon(recipient,0,1,8);
        }
        finally { ClearPresentation(); }
    }

    internal async Task ShowReceivedItem(BattleActor recipient, int id)
    {
        try
        {
            await ScriptAction(recipient,1,false,false);
            itemPicture = effects.Item(id);
            itemAlpha = 1;
            PlaySound(14);
            await RaiseItemIcon(recipient,0,1,8);
        }
        finally { itemPicture = null; EndPose(recipient); QueueRedraw(); }
    }
}
