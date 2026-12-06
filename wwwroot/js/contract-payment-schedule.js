(function (root) {
    'use strict';

    const MS_PER_DAY = 86400000;

    function parseUtcDate(value) {
        if (typeof value === 'string') {
            const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
            if (match) {
                const year = Number(match[1]);
                const month = Number(match[2]) - 1;
                const day = Number(match[3]);
                const parsed = new Date(Date.UTC(year, month, day));
                if (parsed.getUTCFullYear() === year && parsed.getUTCMonth() === month && parsed.getUTCDate() === day) {
                    return parsed;
                }
            }
        }
        const now = new Date();
        return new Date(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()));
    }

    function hasValidDate(value) {
        if (typeof value !== 'string') return false;
        const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value.trim());
        if (!match) return false;
        const year = Number(match[1]);
        const month = Number(match[2]) - 1;
        const day = Number(match[3]);
        const parsed = new Date(Date.UTC(year, month, day));
        return parsed.getUTCFullYear() === year && parsed.getUTCMonth() === month && parsed.getUTCDate() === day;
    }

    function formatUtcDate(date) {
        return date.toISOString().slice(0, 10);
    }

    function addDays(date, days) {
        return new Date(date.getTime() + days * MS_PER_DAY);
    }

    function addMonths(date, months) {
        const startYear = date.getUTCFullYear();
        const startMonth = date.getUTCMonth();
        const day = date.getUTCDate();
        const targetMonthIndex = startMonth + months;
        const targetYear = startYear + Math.floor(targetMonthIndex / 12);
        const targetMonth = ((targetMonthIndex % 12) + 12) % 12;
        const daysInTargetMonth = new Date(Date.UTC(targetYear, targetMonth + 1, 0)).getUTCDate();
        return new Date(Date.UTC(targetYear, targetMonth, Math.min(day, daysInTargetMonth)));
    }

    function exactCalendarMonths(startDate, endDate) {
        for (const candidateEnd of [addDays(endDate, 1), endDate]) {
            const monthsDiff = (candidateEnd.getUTCFullYear() - startDate.getUTCFullYear()) * 12
                + (candidateEnd.getUTCMonth() - startDate.getUTCMonth());
            if (monthsDiff > 0 && formatUtcDate(addMonths(startDate, monthsDiff)) === formatUtcDate(candidateEnd)) {
                return monthsDiff;
            }
        }
        return null;
    }

    function distributeInstallmentDates(startValue, endValue, count) {
        const safeCount = Math.max(parseInt(count, 10) || 1, 1);
        const startDate = parseUtcDate(startValue);
        const dates = [];

        if (hasValidDate(endValue)) {
            const endDate = parseUtcDate(endValue);
            if (endDate.getTime() > startDate.getTime()) {
                const totalMonths = exactCalendarMonths(startDate, endDate);
                if (totalMonths !== null && totalMonths % safeCount === 0) {
                    const stepMonths = totalMonths / safeCount;
                    for (let index = 0; index < safeCount; index++) {
                        dates.push(formatUtcDate(addMonths(startDate, index * stepMonths)));
                    }
                    return dates;
                }

                const maxOffset = Math.round((endDate.getTime() - startDate.getTime()) / MS_PER_DAY);
                for (let index = 0; index < safeCount; index++) {
                    const offset = Math.min(Math.round(((maxOffset + 1) * index) / safeCount), maxOffset);
                    dates.push(formatUtcDate(addDays(startDate, offset)));
                }
                return dates;
            }
        }

        for (let index = 0; index < safeCount; index++) {
            dates.push(formatUtcDate(addMonths(startDate, index)));
        }
        return dates;
    }

    const api = { distributeInstallmentDates };
    if (typeof module === 'object' && module.exports) module.exports = api;
    else root.ContractPaymentSchedule = api;
})(typeof window !== 'undefined' ? window : globalThis);
