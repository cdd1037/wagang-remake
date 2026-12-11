using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private static readonly string[] AxeLines = ["劈脑袋！","掏耳朵！","小鬼剔牙！"];

    internal void BeginStrikes(IReadOnlyList<AttackRound> rounds,SpecialAttack? special)
    {
        presented.BeginStrikes(session!,rounds,special);
        presenting = true;
        QueueRedraw();
    }

    internal void EndStrikes()
    {
        ClearPresentation();
        StrikeVisibilityChanged?.Invoke();
    }

    internal async Task ShowStrikes(IReadOnlyList<CombatHit> hits, Action<BattleActor> focus,
        SpecialAttack? special,Func<CombatHit,Task> beforeStrike,Func<BattleActor,string,Task> speak,HammerBarrage? barrage = null)
    {
        if (session == null || hits.Count == 0 && barrage == null) return;
        try
        {
            if (barrage != null)
            {
                focus(barrage.User);
                await ShowTechniqueBanner(AttackTechnique.HammerBarrage.Name());
                if (barrage.OpeningGrowth.Count > 0) await ShowGrowth(barrage.OpeningGrowth,barrage.User);
            }
            if (special != null)
            {
                var actor = session.Actor(hits[0].Attacker);
                focus(actor);
                if (special.Approach.Count > 0)
                {
                    var follower = special.Approach[1];
                    if (follower.ClearedStatus != 0)
                    {
                        var followerFrame = presented[follower.Unit];
                        int status = followerFrame.Status ?? follower.Unit.Status;
                        followerFrame.Status = status | follower.ClearedStatus;
                        await PlayEffect(0x2c,[follower.Unit],null);
                        followerFrame.Status = status & ~follower.ClearedStatus;
                    }
                    await ShowSpecialWalk(special.Approach[0],focus);
                    await speak(follower.Unit,"哪里逃？");
                    await ShowSpecialWalk(follower,focus);
                }
                if (special.Move == SpecialMove.Sweep) await speak(actor,"滚开，滚开！");
                if (special.Banner)
                {
                    await ShowTechniqueTitle(special.Name);
                    if (special.Move == SpecialMove.Intimidate) await SweepTechniqueShade(false);
                }
                await ShowSpecialBuffs(special.Before,focus);
            }
            int blow = 0;
            for (int start=0; start<hits.Count;)
            {
                int end=start+1;
                while (end<hits.Count && hits[end].Secondary) end++;
                var main = hits[start];
                var attacker = session.Actor(main.Attacker);
                var defender = session.Actor(main.Defender);
                if (main.Facing is {} facing)
                {
                    presented[attacker].Facing = facing.AttackDirection;
                    presented[defender].Facing = facing.DefenderBefore;
                }
                if (main.Technique is {} technique)
                {
                    focus(attacker);
                    await ShowTechniqueBanner(technique.Name());
                }
                focus(defender);
                if (special != null && special.Move != SpecialMove.Intimidate)
                    await SweepTechniqueShade(true);
                if (special?.Move == SpecialMove.ThreeAxes)
                    await speak(attacker,AxeLines[blow++]);
                await beforeStrike(main);
                await StrikeSteps(hits,start,end,special?.Move == SpecialMove.ThreeHammers);
                captions.Clear();
                for (int i=start; i<end; i++)
                {
                    var hit = hits[i];
                    var unit = session.Actor(hit.Defender);
                    presented[unit].Status = hit.StatusAfter;
                    if (hit.MovementLowered) await ShowSpecialBuffs([new(unit,5,false)],focus);
                    var before = hit.ArmorBefore with { HP = hit.Before.HP, MP = hit.Before.MP };
                    if (!CellVisible(PresentedPosition(unit))) focus(unit);
                    var spent = before with { HP = hit.RemainingHP, MP = before.MP-hit.MagicLoss };
                    await ShowGauge(unit,attacker,before,spent.HP,spent.MP+hit.SilentMagicLoss,armor:hit.ArmorGain);
                    GrowthChange? armor = hit.Growth is { Count: > 0 } changes && changes[0].Person == hit.Defender
                        ? changes[0] : null;
                    if (armor is {} growth) spent = growth.After with { HP = spent.HP, MP = spent.MP };
                    presented[unit].Health = (spent.HP,spent.MaxHP);
                    EndPose(unit);
                    if (armor is {} report) await ShowGrowthReports(unit,report.Before,report.After);
                    if (hit.BunHealing > 0)
                    {
                        await ShowAutomaticBun(unit,spent,hit.BunHealing);
                        presented[unit].Health = (spent.HP+hit.BunHealing,spent.MaxHP);
                    }
                }
                var last = hits[end-1];
                var other = session.Actor(last.Defender);
                var drain = last.LifeDrain;
                foreach (var change in last.Growth ?? [])
                {
                    if (change.Person == last.Defender) continue; // Already shown in this target's panel.
                    var unit = session.Actor(change.Person);
                    if (!CellVisible(PresentedPosition(unit))) focus(unit);
                    var startReading = drain?.Before ?? change.Before;
                    await ShowGrowth(change,other,startReading);
                    drain = null;
                }
                if (drain is {} recovery)
                {
                    var unit = session.Actor(recovery.Person);
                    await ShowGauge(unit,other,recovery.Before,recovery.After.HP,recovery.After.MP,longHold:true);
                    presented[unit].Health = (recovery.After.HP,recovery.After.MaxHP);
                }
                if (last.AttackerActionFlagsBefore.HasValue)
                {
                    presented[attacker].ActionFlags = null;
                    QueueRedraw();
                }
                StrikeVisibilityChanged?.Invoke();
                start=end;
            }
            if (barrage != null)
            {
                foreach (var status in barrage.Statuses) presented[status.Unit].Status = status.After;
                StrikeVisibilityChanged?.Invoke();
            }
            if (special != null)
            {
                foreach (var walk in special.Displacements) await ShowSpecialWalk(walk,focus);
                if (special.Move != SpecialMove.Charge) await SweepTechniqueShade(false);
                await ShowSpecialBuffs(special.After,focus);
                if (special.Move == SpecialMove.Charge)
                    await SweepTechniqueShade(false);
            }
        }
        finally { ResetTechniqueShade(); }
    }

    private async Task ShowSpecialWalk(SpecialWalk step,Action<BattleActor> focus)
    {
        focus(step.Unit);
        exposedStrikeUnits.Remove(step.Unit);
        if (presented.Find(step.Unit) is { Status: int status } frame) frame.Status = status & ~step.ClearedStatus;
        await Walk(step.Unit,step.Path,step.From);
        if (step.Path.Count > 0)
        {
            presented[step.Unit].Position = step.Path[^1];
            var previous = step.Path.Count > 1 ? step.Path[^2] : step.From;
            presented[step.Unit].Facing = BattleActor.Direction(previous,step.Path[^1],PresentedFacing(step.Unit));
        }
        QueueRedraw();
        StrikeVisibilityChanged?.Invoke();
    }

    private async Task StrikeSteps(IReadOnlyList<CombatHit> hits, int start, int end,bool threeHammers)
    {
        var main = hits[start];
        var attacker = session!.Actor(main.Attacker);
        var defender = session.Actor(main.Defender);
        if (techniqueMasked)
        {
            exposedStrikeUnits.Add(attacker);
            exposedStrikeUnits.Add(defender);
        }
        int facing = PresentedFacing(attacker);
        int guard = main.Facing?.ReactionDirection ?? PresentedFacing(defender);
        int table = main.Attacker is 0 or 204 ? 0x42bef2 : threeHammers ? 0x42bf08 : 0x40572e;
        int family = attacker.Data.Family;
        int swing = (uint)family < 27 ? effects.Engine.ByteAt(0x4400df+family) : 0;
        bool hurt = main.Damage > 0;
        bool loss = hurt || main.MagicLoss > 0;
        Stand(defender,PresentedFacing(defender));
        double remaining = 0;
        async Task Wait(double seconds)
        {
            if (SkipPresentation) return;
            // Carry frame rounding forward so consecutive 50 ms beats keep their cadence.
            remaining = Math.Max(0,remaining+seconds);
            QueueRedraw();
            do
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                remaining -= GetProcessDeltaTime();
            } while (remaining > 1e-6 && !SkipPresentation);
        }
        for (int step=0; step<23; step++)
        {
            int action = step<22 ? effects.Engine.ByteAt(table+step) : 9;
            switch (action)
            {
                case 0:
                    Stand(attacker,facing);
                    Stand(defender,PresentedFacing(defender));
                    break;
                case 8:
                    EndPose(attacker);
                    for (int i=start; i<end; i++)
                    {
                        var hit = hits[i];
                        var unit = session.Actor(hit.Defender);
                        damageNumbers.Remove(unit);
                        // Keep the recovery pose through the change panel while HP is still staged.
                        if (hit.RemainingHP < hit.Before.MaxHP/5)
                            staged[unit] = new(UnitSheet.Move,9,false);
                        else EndPose(unit);
                        if (i != start) await Wait(0.1);
                    }
                    break;
                case 1: case 3:
                    Stand(defender,PresentedFacing(defender));
                    AttackPose(attacker,facing,action == 1 ? 0 : 1);
                    break;
                case 10:
                    PlaySound(37-swing);
                    break;
                case 2:
                    Stand(defender,PresentedFacing(defender));
                    int frame = swing == 0 ? 1 : 0;
                    AttackPose(attacker,facing,frame);
                    if (main.Critical)
                    {
                        PlaySound(33);
                        for (int tick=0; tick<6; tick++)
                        {
                            AttackPose(attacker,facing,frame,1+tick/2);
                            await Wait(0.05);
                        }
                        AttackPose(attacker,facing,frame);
                    }
                    if (swing == 0) await Wait(0.4);
                    break;
                case 4: case 5: case 6: case 7:
                    AttackPose(attacker,facing,action == 4 ? 2 : 3);
                    bool recoil = action is 4 or 5;
                    int tone = recoil && loss ? action == 5 && main.Critical ? -1 : 12 : 0;
                    if (main.Before.HP > 0)
                        React(defender,guard,hurt,tone,recoil ? hurt && !main.Critical ? 4 : 8 : 0);
                    if (recoil && main.TurnsDefender) presented[defender].Facing = guard;
                    if (action == 4)
                        PlaySound(main.Before.HP == 0 ? 7 : (loss ? 35 : 30)+(main.Critical ? 1 : 0));
                    if (action == 7)
                    {
                        for (int i=start; i<(step == 16 ? end : start+1); i++)
                        {
                            var hit = hits[i];
                            var target = session.Actor(hit.Defender);
                            if (i != start) await Wait(0.05);
                            if (hit.Before.HP == 0) continue;
                            if (i != start)
                            {
                                if (techniqueMasked) exposedStrikeUnits.Add(target);
                                React(target,PresentedFacing(target),hit.Damage>0);
                                await Wait(0.05);
                            }
                            int amount = hit.Damage > 0 ? hit.Damage : hit.MagicLoss;
                            if (amount > 0)
                                damageNumbers[target] = (amount,hit.Damage == 0 ? 0x45 : hit.Critical ? 0x2a : 0x12,
                                    hit.Damage > 0 && hit.Critical ? 0x45 : 0x18);
                            if (i != start) PlaySound((amount > 0 ? 35 : 30)+(main.Critical ? 1 : 0));
                        }
                    }
                    break;
            }
            await Wait(0.05);
        }
    }

    private async Task ShowSpecialBuffs(IReadOnlyList<SpecialBuff> changes,Action<BattleActor> focus)
    {
        foreach (var (unit,stat,raised) in changes)
        {
            focus(unit);
            captions[unit] = (BuffNames[stat]+(raised ? "↑" : "↓"),raised ? Colors.Gold : Colors.Plum);
            await PlayEffect(raised ? BuffEffects[stat].Up : BuffEffects[stat].Down,[unit],null);
            captions.Remove(unit);
        }
    }
}
