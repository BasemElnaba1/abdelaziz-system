const test = require('node:test');
const assert = require('node:assert/strict');
const {matches, filterError, selectionSummary, retainVisibleSelection, selectVisible} = require('../../wwwroot/js/payment-cheque-workflow.js');
const row = {search:'Alice C-104 Marina 201 CHQ-0007 1250.50', tenant:'Alice 42', contract:'C-104 104', location:'Marina 201', cheque:'CHQ-0007', amount:'1250.50', due:'2026-09-20', status:'Received', ready:'true', account:'10'};
const filters = values => ({q:'', tenant:'', contract:'', location:'', cheque:'', min:'', max:'', from:'', to:'', status:'', ...values});
test('combines tenant, contract, unit, cheque, exact amount and inclusive dates', () => {
    const combined = filters({tenant:'alice', contract:'C-104', location:'201', cheque:'0007', min:'1250.50', max:'1250.50', from:'2026-09-20', to:'2026-09-20', status:'ReadyForBank'});
    assert.equal(matches(row, combined), true);
    for(const field of ['tenant','contract','location','cheque']) assert.equal(matches(row, {...combined, [field]:'unmatched'}), false);
    assert.equal(matches(row, {...combined, max:'1250.49', min:''}), false);
    assert.equal(matches(row, {...combined, from:'2026-09-21', to:''}), false);
    assert.equal(matches(row, filters({q:'alice 0007 marina'})), true);
    assert.equal(matches(row, filters({q:'alice unknown'})), false);
});
test('status and missing due dates remain distinct', () => {
    assert.equal(matches({...row, ready:'false'}, filters({status:'ReadyForBank'})), false);
    assert.equal(matches({...row, status:'Returned',ready:'false'}, filters({status:'Returned'})), true);
    assert.equal(matches({...row, due:''}, filters({from:'2026-01-01'})), false);
    assert.equal(matches({...row, due:''}, filters()), true);
    assert.ok(filterError(filters({min:'200',max:'100'})));
    assert.ok(filterError(filters({from:'2026-10-01',to:'2026-09-01'})));
});
test('select all includes only visible eligible cheque IDs and drops hidden selections', () => {
    const rows = [
        {...row, id:'1',visible:true,selected:false},
        {...row, id:'2',visible:false,selected:true},
        {...row, id:'3',visible:true,ready:'false',selected:false},
        {...row, id:'4',visible:true,selected:false}
    ];
    assert.deepEqual(selectVisible(rows,true).map(item=>item.id),['1','4']);
    rows[0].visible=false;
    assert.deepEqual(retainVisibleSelection(rows).map(item=>item.id),['4']);
    assert.deepEqual(selectVisible(rows,false),[]);
});
test('selection totals use cents and a batch must use one assigned account', () => {
    assert.deepEqual(selectionSummary([{...row,amount:'0.10'},{...row,amount:'0.20'}]),{count:2,cents:30,error:''});
    assert.ok(selectionSummary([row,{...row,account:'11'}]).error);
    assert.ok(selectionSummary([{...row,account:''}]).error);
    assert.equal(selectionSummary([row]).count,1);
    assert.equal(selectionSummary([row]).cents,125050);
});

test('upcoming filter excludes ready, settled and returned rows unless explicitly marked upcoming', () => {
    assert.equal(matches({...row, upcoming:'true', ready:'false'}, filters({status:'Upcoming'})), true);
    for (const status of ['Received', 'SentToBank', 'Withdrawn', 'Returned'])
        assert.equal(matches({...row, status, upcoming:'false'}, filters({status:'Upcoming'})), false);
    assert.equal(matches(row, filters({status:'Upcoming'})), false);
    assert.equal(matches({...row, upcoming:'true'}, filters({status:'Upcoming', tenant:'unknown'})), false);
});

test('CashOnHand and TransferredToBank status filters match dedicated row attributes', () => {
    const cashOnHandRow = {...row, status:'Collected', ready:'false', cashOnHand:'true', cashTransferred:'false'};
    const transferredRow = {...row, status:'Collected', ready:'false', cashOnHand:'false', cashTransferred:'true'};
    assert.equal(matches(cashOnHandRow, filters({status:'CashOnHand'})), true);
    assert.equal(matches(transferredRow, filters({status:'CashOnHand'})), false);
    assert.equal(matches(transferredRow, filters({status:'TransferredToBank'})), true);
    assert.equal(matches(cashOnHandRow, filters({status:'TransferredToBank'})), false);
});
