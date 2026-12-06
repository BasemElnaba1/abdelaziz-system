const test = require('node:test');
const assert = require('node:assert/strict');
const { distributeInstallmentDates } = require('../../wwwroot/js/contract-payment-schedule.js');

test('distributes 12-month inclusive contract installments evenly without UTC shift', () => {
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 4),
        ['2026-12-01', '2027-03-01', '2027-06-01', '2027-09-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 2),
        ['2026-12-01', '2027-06-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 3),
        ['2026-12-01', '2027-04-01', '2027-08-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 6),
        ['2026-12-01', '2027-02-01', '2027-04-01', '2027-06-01', '2027-08-01', '2027-10-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 12),
        [
            '2026-12-01', '2027-01-01', '2027-02-01', '2027-03-01',
            '2027-04-01', '2027-05-01', '2027-06-01', '2027-07-01',
            '2027-08-01', '2027-09-01', '2027-10-01', '2027-11-01'
        ]
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2027-11-30', 1),
        ['2026-12-01']
    );
});

test('handles 6-month, 24-month, and exclusive end-date calendar spans', () => {
    assert.deepEqual(
        distributeInstallmentDates('2026-01-01', '2026-06-30', 2),
        ['2026-01-01', '2026-04-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-01-01', '2027-12-31', 4),
        ['2026-01-01', '2026-07-01', '2027-01-01', '2027-07-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-01-01', '2027-01-01', 4),
        ['2026-01-01', '2026-04-01', '2026-07-01', '2026-10-01']
    );
});

test('clamps month-end dates and distributes non-divisible day spans evenly', () => {
    const monthly = distributeInstallmentDates('2026-01-31', '2027-01-30', 12);
    assert.equal(monthly[0], '2026-01-31');
    assert.equal(monthly[1], '2026-02-28');
    assert.equal(monthly[2], '2026-03-31');
    assert.equal(monthly[3], '2026-04-30');

    assert.deepEqual(
        distributeInstallmentDates('2026-01-01', '2026-12-31', 5),
        ['2026-01-01', '2026-03-15', '2026-05-27', '2026-08-08', '2026-10-20']
    );
});

test('falls back to monthly increments when EndDate is missing or before StartDate', () => {
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '', 3),
        ['2026-12-01', '2027-01-01', '2027-02-01']
    );
    assert.deepEqual(
        distributeInstallmentDates('2026-12-01', '2026-11-01', 2),
        ['2026-12-01', '2027-01-01']
    );
});
