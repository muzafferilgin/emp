const XLSX = require('xlsx');
const fs = require('fs');

const excelPath = 'c:/Users/Muzaffer/Desktop/paylasilan/EMP/wwwroot/EGM.xlsm';
const jsonPath = 'c:/Users/Muzaffer/Desktop/paylasilan/EMP/wwwroot/json/Categories.json';
const sheetName = 'Kategori_Hiyerarşisi';

try {
    const jsonData = JSON.parse(fs.readFileSync(jsonPath, 'utf8'));
    const workbook = XLSX.readFile(excelPath);
    const worksheet = workbook.Sheets[sheetName];
    const excelData = XLSX.utils.sheet_to_json(worksheet);

    // 1. Detect all columns
    const allKeys = new Set();
    excelData.forEach(row => Object.keys(row).forEach(k => allKeys.add(k)));
    console.log('ALL Excel Columns:', Array.from(allKeys));

    // 2. Flatten JSON
    const jsonMap = new Map(); // ID -> Node
    function traverse(node, path = []) {
        for (const key in node) {
            const item = node[key];
            const currentPath = [...path, key];
            if (item.categoryId) {
                jsonMap.set(String(item.categoryId), {
                    name: item.categoryName,
                    level: item.level,
                    productId: item.productId,
                    fullPath: currentPath.join(' > ')
                });
            }
            if (item.children) traverse(item.children, currentPath);
        }
    }
    traverse(jsonData);
    console.log(`JSON Unique IDs: ${jsonMap.size}`);

    // 3. Flatten Excel (Smart Detection)
    // Looking for columns like 'Kategori ID', 'Category ID'
    // Filter by VehicleType=1 (Handling typo 'VehcileType')
    const excelMap = new Map(); // ID -> Row
    let filteredCount = 0;

    excelData.forEach((row, index) => {
        // Filter check
        const vType = row['VehcileType'] || row['VehicleType']; // Handle typo
        if (vType != 1) return; // Skip non-1
        filteredCount++;

        // Try to find ID column
        // Based on previous run: 'Kategori ID' matches
        const id = row['Kategori ID'] || row['CategoryID'];
        if (id) {
            excelMap.set(String(id), row);
        }
    });
    console.log(`Excel Unique IDs (Filtered VehicleType=1): ${excelMap.size} (from ${filteredCount} rows)`);

    // 4. Comparison
    let missingInJson = 0;
    let missingInExcel = 0;
    let nameMismatches = 0;

    // Check Excel -> JSON
    console.log('\n--- Checking Excel items against JSON ---');
    const missingExamples = [];
    excelMap.forEach((row, id) => {
        if (!jsonMap.has(id)) {
            missingInJson++;
            if (missingExamples.length < 5) missingExamples.push(`${id} (${row['Kategori Adı (İngilizce/Diğer)'] || 'NoName'})`);
        } else {
            const jsonItem = jsonMap.get(id);
            const excelName = row['Kategori Adı (İngilizce/Diğer)'];
            if (excelName && jsonItem.name !== excelName) {
                // Formatting loose check?
                if (jsonItem.name.trim() !== excelName.trim()) {
                    nameMismatches++;
                    // console.log(`Name Mismatch [${id}]: Excel="${excelName}" vs JSON="${jsonItem.name}"`);
                }
            }
        }
    });

    console.log(`IDs present in Excel but MISSING in JSON: ${missingInJson}`);
    if (missingExamples.length > 0) console.log('Examples:', missingExamples);

    // Check JSON -> Excel
    console.log('\n--- Checking JSON items against Excel ---');
    jsonMap.forEach((item, id) => {
        if (!excelMap.has(id)) {
            missingInExcel++;
        }
    });
    console.log(`IDs present in JSON but MISSING in Excel: ${missingInExcel}`);
    console.log(`Name Mismatches: ${nameMismatches}`);

    // Check Product ID mapping
    // Excel might have 'VehcileType' or 'LinkID' corresponding to ProductID
    // Let's check correlation
    let productIdMatches = 0;
    let productIdMismatches = 0;

    excelMap.forEach((row, id) => {
        if (jsonMap.has(id)) {
            const jsonItem = jsonMap.get(id);
            // Assuming Excel column is 'VehcileType' or similar
            // Check if column exists
            const excelPid = row['VehcileType'] || row['LinkID'];
            if (excelPid) {
                if (String(excelPid) === String(jsonItem.productId)) {
                    productIdMatches++;
                } else {
                    productIdMismatches++;
                }
            }
        }
    });
    console.log(`ProductID Matches: ${productIdMatches}`);
    console.log(`ProductID Mismatches: ${productIdMismatches}`);

} catch (e) {
    console.error(e);
}
