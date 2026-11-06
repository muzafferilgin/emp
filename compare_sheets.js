const XLSX = require('xlsx');
const fs = require('fs');

const excelPath = 'c:/Users/Muzaffer/Desktop/paylasilan/EMP/wwwroot/EGM.xlsm';
const sheetHier = 'Kategori_Hiyerarşisi';
const sheetAll = 'AllCategories';

console.log(`Reading Excel file: ${excelPath}...`);
const workbook = XLSX.readFile(excelPath);

function getSheetData(sheetName) {
    if (!workbook.SheetNames.includes(sheetName)) {
        console.error(`Sheet '${sheetName}' not found! Available: ${workbook.SheetNames.join(', ')}`);
        return null;
    }
    const worksheet = workbook.Sheets[sheetName];
    // Use raw: false to get formatted strings if needed, but raw: true is safer for IDs
    return XLSX.utils.sheet_to_json(worksheet, { defval: null });
}

const dataHier = getSheetData(sheetHier);
const dataAll = getSheetData(sheetAll);

if (dataHier && dataAll) {
    console.log(`\n--- Schema Analysis ---`);
    console.log(`'${sheetHier}' Row Count: ${dataHier.length}`);

    console.log(`'${sheetAll}' Row Count: ${dataAll.length}`);

    // --- FILTER & NORMALIZE ---
    // Filter AllCategories by VehicleType=1 if present? 
    // Let's count VehicleTypes in AllCategories first
    const vTypesAll = new Map();
    dataAll.forEach(r => {
        const vt = r['VehcileType'] || r['VehicleType'] || 'Unknown';
        vTypesAll.set(vt, (vTypesAll.get(vt) || 0) + 1);
    });
    console.log(`\nVehicleType Distribution in '${sheetAll}':`, Object.fromEntries(vTypesAll));

    // Filter Hierarchy by VehicleType=1 (known good practice)
    const hierFiltered = dataHier.filter(r => (r['VehcileType'] || r['VehicleType']) == 1);
    console.log(`'${sheetHier}' (VehicleType=1): ${hierFiltered.length}`);

    // Filter AllCategories by VehicleType=1
    const allFiltered = dataAll.filter(r => (r['VehcileType'] || r['VehicleType']) == 1);
    console.log(`'${sheetAll}' (VehicleType=1): ${allFiltered.length}`);

    // Use FILTERED data for ID comparison
    const targetHier = hierFiltered;
    // const targetAll = allFiltered; 
    // Wait, user asked for comparison. Should I compare filtered or raw?
    // Let's compare Filtered vs Filtered to see if they align on the "Car" domain.
    const targetAll = allFiltered;

    console.log(`\n--- Comparison (VehicleType=1 Only) ---`);


    const idColHier = 'Kategori ID';
    const idColAll = 'CategoryId';

    if (idColHier && idColAll) {
        const mapHier = new Map();
        targetHier.forEach(r => mapHier.set(String(r[idColHier]), r));

        const mapAll = new Map();
        targetAll.forEach(r => mapAll.set(String(r[idColAll]), r));

        console.log(`Unique IDs in '${sheetHier}' (Filtered): ${mapHier.size}`);
        console.log(`Unique IDs in '${sheetAll}' (Filtered): ${mapAll.size}`);

        const onlyInHier = [];
        const onlyInAll = [];
        const commonIds = [];

        mapHier.forEach((v, k) => {
            if (!mapAll.has(k)) onlyInHier.push(k);
            else commonIds.push(k);
        });

        mapAll.forEach((v, k) => {
            if (!mapHier.has(k)) onlyInAll.push(k);
        });

        console.log(`IDs ONLY in '${sheetHier}': ${onlyInHier.length}`);
        if (onlyInHier.length > 0) console.log(`Examples: ${onlyInHier.slice(0, 5).join(', ')}`);

        console.log(`IDs ONLY in '${sheetAll}': ${onlyInAll.length}`);
        if (onlyInAll.length > 0) console.log(`Examples: ${onlyInAll.slice(0, 5).join(', ')}`);

        console.log(`Common IDs: ${commonIds.length}`);

        // Check content consistency for common IDs
        const nameColHier = 'Kategori Adı (İngilizce/Diğer)';
        const nameColAll = 'CategoryDesc'; // Updated

        if (nameColAll && nameColHier) {
            let mismatches = 0;
            commonIds.forEach(id => {
                const rowHier = mapHier.get(id);
                const rowAll = mapAll.get(id);
                // Safe access
                const nameHier = rowHier ? String(rowHier[nameColHier] || '').trim() : '';
                const nameAll = rowAll ? String(rowAll[nameColAll] || '').trim() : '';

                if (nameHier !== nameAll) {
                    mismatches++;
                    if (mismatches <= 5) {
                        console.log(`Name Mismatch [${id}]: '${nameHier}' vs '${nameAll}'`);
                    }
                }
            });
            console.log(`Total Name Mismatches: ${mismatches}`);
        }
    }
}
