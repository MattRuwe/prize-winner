// Space launch's shape on the name board: planets, a beam of light and a countdown (nameboard.js, CAP-07).
(function () {
    // How tall the countdown is with no winner showing. The planets leave it a strip at the top.
    const stripOf = area => Math.max(52, Math.min(150, area.height * 0.13));

    window.nameboard.shapes['space-launch'] = {
        width: 122, narrow: 107, height: 122, rise: 12, gap: 10, padX: 8, padY: 8, font: 30, variants: 5, order: 'reading', round: true,
        pointer: true, countdown: true, wideCard: true,
        region: function (area, winner) {
            const top = winner ? 8 : stripOf(area) + 12;
            return { x: area.x + 14, y: area.y + top, width: area.width - 28, height: area.height - top - 14, top: 0, bottom: 0 };
        },
        // The next draw can start while the planets still leave the last winner's room. The countdown goes there, bigger.
        scene: function (area, winner) {
            const count = winner ? Math.min(240, winner.height * 0.7, winner.width * 0.5) : stripOf(area);
            return {
                '--count': count,
                '--count-x': winner ? winner.x + winner.width / 2 : area.x + area.width / 2,
                '--count-y': winner ? winner.y + (winner.height - count) / 2 : area.y + 8,
            };
        },
    };
})();
