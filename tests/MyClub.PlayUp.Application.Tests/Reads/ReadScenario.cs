// -----------------------------------------------------------------------
// <copyright file="ReadScenario.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// A running group phase feeding a cup, with every match played: the two best teams of each group qualify.
/// The paths target cup slots or the cup population, and may already be applied.
/// </summary>
internal sealed class ReadScenario
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly Competition _competition;
    private readonly Stage[] _stages;
    private readonly Dictionary<StageId, IReadOnlyList<Match>> _matches;

    private ReadScenario(Competition competition, Stage[] stages, Dictionary<StageId, IReadOnlyList<Match>> matches)
    {
        _competition = competition;
        _stages = stages;
        _matches = matches;
    }

    private Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Rows =>
        _matches.ToDictionary(pair => pair.Key, pair => StageStartReadinessGuard.ToSummaryRows(pair.Value));

    public static ReadScenario GroupsIntoCup(int groupCount, bool toSlots, bool applied)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 10, 30, 18, 0, 0, TimeSpan.Zero));
        var competition = CreateCompetition.Execute("Groups into cup", clock);
        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), clock);
        source.AddMatchday(1, clock);
        competition.AddStage(source.Id, clock);
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), clock);
        cup.AddRound("First round", clock);
        competition.AddStage(cup.Id, clock);

        var matches = new List<Match>();
        var paths = new List<QualificationPath>();
        for (var index = 0; index < groupCount; index++)
        {
            var group = source.AddGroup($"G{index:00}", clock);
            var teams = Enumerable.Range(0, 4)
                .Select(team => AddEntry.Execute(competition, $"G{index:00}-T{team}", clock).Id)
                .ToArray();
            foreach (var team in teams)
            {
                source.AssignEntryToGroup(group.Id, team);
            }

            for (var home = 0; home < teams.Length; home++)
            {
                for (var away = home + 1; away < teams.Length; away++)
                {
                    var match = Match.Create(competition.Id, source.Id, teams[home], teams[away], clock);
                    match.Start(clock);
                    match.Finish(new MatchResult(ResultType.Played, new Score(4 - home, 0)), clock);
                    matches.Add(match);
                }
            }

            for (var position = 1; position <= 2; position++)
            {
                var order = (index * 2) + position;
                if (toSlots)
                {
                    cup.AddSlot($"S{order:00}");
                }

                paths.Add(new QualificationPath(
                    order,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, position),
                    toSlots ? PathDestination.ForSlot(cup.Id, $"S{order:00}") : PathDestination.ForPopulation(cup.Id)));
            }
        }

        source.ReplaceQualificationRules(new QualificationRules(paths), clock);
        Stage[] stages = [source, cup];
        var scenario = new ReadScenario(
            competition,
            stages,
            new Dictionary<StageId, IReadOnlyList<Match>> { [source.Id] = matches });
        competition.Prepare(clock);
        competition.Start(clock);
        source.Prepare(clock);
        StartStageTestSupport.ExecuteForLoadedMatches(source, clock, matches);
        if (!applied) return scenario;
        var standings = PhaseStandings.From(competition, source, matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        ApplyQualification.Execute(source, overall, groups, matches, stages, NoPenalties, clock);

        return scenario;
    }

    public OverviewViewDto Overview() =>
        OverviewAssembler.Assemble(_competition, _stages, _stages.DrawsByStage(), Rows, new Dictionary<StageId, StageSchedule>(), NoPenalties);

    public NeedsAttentionDto Attention() =>
        NeedsAttentionAssembler.Assemble(_competition, _stages, _stages.DrawsByStage(), Rows, NoPenalties);

    public StructureViewDto Structure() =>
        StructureViewAssembler.Assemble(_competition, _stages, _stages.DrawsByStage(), NoPenalties, matchSummariesByStage: Rows);

    public ConsultationViewDto Consultation() =>
        ConsultationAssembler.Assemble(_competition, _stages, _matches, new Dictionary<StageId, StageSchedule>(), NoPenalties);
}
