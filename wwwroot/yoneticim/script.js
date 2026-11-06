function initializeAdminLayout() {
    // Initialize Sales Chart
    const ctx = document.getElementById('salesChart');
    if (ctx) {
        try {
            if (typeof Chart !== 'undefined') {
                new Chart(ctx, {
                    type: 'line',
                    data: {
                        labels: ['Paz', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt'],
                        datasets: [{
                            label: 'Haftalık Satış (TL)',
                            data: [12000, 19000, 15000, 25000, 22000, 30000, 28000],
                            borderColor: '#7f56d9',
                            backgroundColor: 'rgba(127, 86, 217, 0.1)',
                            borderWidth: 3,
                            tension: 0.4,
                            fill: true,
                            pointBackgroundColor: '#7f56d9',
                            pointBorderColor: '#fff',
                            pointHoverRadius: 6
                        }]
                    },
                    options: {
                        responsive: true,
                        maintainAspectRatio: false,
                        plugins: {
                            legend: {
                                display: false
                            },
                            tooltip: {
                                backgroundColor: '#101828',
                                titleFont: { family: 'Outfit' },
                                bodyFont: { family: 'Outfit' },
                                padding: 12,
                                cornerRadius: 8
                            }
                        },
                        scales: {
                            y: {
                                beginAtZero: true,
                                grid: {
                                    color: 'rgba(255, 255, 255, 0.05)',
                                    drawBorder: false
                                },
                                ticks: {
                                    color: '#98a2b3',
                                    font: { family: 'Outfit' },
                                    callback: function(value) {
                                        return '₺' + value.toLocaleString();
                                    }
                                }
                            },
                            x: {
                                grid: {
                                    display: false
                                },
                                ticks: {
                                    color: '#98a2b3',
                                    font: { family: 'Outfit' }
                                }
                            }
                        }
                    }
                });
            } else {
                console.warn('Chart.js is not loaded.');
            }
        } catch (error) {
            console.error('Error initializing chart:', error);
        }
    }

    // Collapsible Sidebar Dropdowns (Stock Management, etc. & Pcoded menus)
    const dropdownToggles = document.querySelectorAll('.sidebar-dropdown-toggle, .pcoded-hasmenu > a');
    dropdownToggles.forEach(toggle => {
        toggle.addEventListener('click', function(e) {
            e.preventDefault();
            e.stopPropagation();
            
            const parent = toggle.closest('.sidebar-dropdown, .pcoded-hasmenu');
            const submenu = parent.querySelector('.sidebar-submenu, .pcoded-submenu');
            const toggleChar = toggle.querySelector('.toggle-char');
            
            const isOpen = parent.classList.contains('open') || 
                           (parent.classList.contains('active') && submenu.style.display !== 'none') ||
                           parent.classList.contains('pcoded-trigger');
            
            if (isOpen) {
                // Collapse
                parent.classList.remove('open');
                parent.classList.remove('active');
                parent.classList.remove('pcoded-trigger');
                if (toggleChar) {
                    toggleChar.textContent = '+';
                }
                
                // Animate height
                submenu.style.maxHeight = submenu.scrollHeight + 'px';
                submenu.offsetHeight; // Force reflow
                submenu.style.maxHeight = '0px';
                
                setTimeout(() => {
                    if (!parent.classList.contains('open') && !parent.classList.contains('pcoded-trigger')) {
                        submenu.style.display = 'none';
                    }
                }, 400);
            } else {
                // Expand
                submenu.style.display = 'block';
                submenu.style.maxHeight = '0px';
                submenu.offsetHeight; // Force reflow
                
                parent.classList.add('open');
                parent.classList.add('active');
                parent.classList.add('pcoded-trigger');
                if (toggleChar) {
                    toggleChar.textContent = '—';
                }
                
                submenu.style.maxHeight = submenu.scrollHeight + 'px';
                setTimeout(() => {
                    if (parent.classList.contains('open') || parent.classList.contains('pcoded-trigger')) {
                        submenu.style.maxHeight = 'none'; // reset to none for dynamic height changes
                    }
                }, 400);
            }
        });
    });

    // Sidebar Active State Management
    const navLinks = document.querySelectorAll('.sidebar-nav a:not(.sidebar-dropdown-toggle):not(.pcoded-hasmenu > a)');
    navLinks.forEach(link => {
        link.addEventListener('click', () => {
            // Remove active from all main li items and submenu li items
            document.querySelectorAll('.sidebar-nav li').forEach(i => {
                if (!i.contains(link)) {
                    i.classList.remove('active');
                    if (i.classList.contains('sidebar-dropdown') || i.classList.contains('pcoded-hasmenu')) {
                        i.classList.remove('open');
                        i.classList.remove('pcoded-trigger');
                        const sub = i.querySelector('.sidebar-submenu, .pcoded-submenu');
                        if (sub) {
                            sub.style.display = 'none';
                            sub.style.maxHeight = '0px';
                        }
                        const tChar = i.querySelector('.toggle-char');
                        if (tChar) tChar.textContent = '+';
                    }
                }
            });
            // Add active to the parent li and grandfather li if inside submenu
            let parent = link.parentElement;
            while (parent && parent !== document.querySelector('.sidebar-nav')) {
                if (parent.tagName === 'LI') {
                    parent.classList.add('active');
                    if (parent.classList.contains('sidebar-dropdown') || parent.classList.contains('pcoded-hasmenu')) {
                        parent.classList.add('open');
                        parent.classList.add('pcoded-trigger');
                    }
                }
                parent = parent.parentElement;
            }
        });
    });

    // Basic Search Simulation
    const searchInput = document.querySelector('.search-box input');
    if (searchInput) {
        searchInput.addEventListener('keypress', (e) => {
            if (e.key === 'Enter') {
                console.log('Aranıyor: ' + searchInput.value);
                // Burada API çağrısı yapılabilir
            }
        });
    }

    // Badge Notification Animation (Simulated)
    const badge = document.querySelector('.badge');
    if (badge) {
        setTimeout(() => {
            badge.style.display = 'block';
        }, 2000);
    }
}

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', initializeAdminLayout);
} else {
    initializeAdminLayout();
}

