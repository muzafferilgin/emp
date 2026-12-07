// EMP Parts B2B - Global Client JavaScript
$(document).ready(function () {
    // ---------------------------------------------------------------
    // 1. Universal AJAX Add-To-Cart Handler
    // Intercepts any form with class .add-to-cart-form across the site
    // ---------------------------------------------------------------
    $(document).on('submit', '.add-to-cart-form', function (e) {
        e.preventDefault();

        var form = $(this);
        var submitBtn = form.find('button[type="submit"]');
        var originalBtnHtml = submitBtn.html();
        
        // Find quantity
        var qtyInput = form.find('input[name="quantity"]');
        var quantity = parseInt(qtyInput.val()) || 1;
        
        // Disable button temporarily to prevent double submission
        // (portal kart butonu .ad ikon gösterir; içeriği değiştirilmez)
        var isCardBtn = submitBtn.hasClass('ad');
        submitBtn.prop('disabled', true);
        if (!isCardBtn) submitBtn.html('<i class="fas fa-spinner fa-spin"></i>');

        $.ajax({
            url: form.attr('action') || '/Cart/AddToCart',
            type: 'POST',
            data: form.serialize(),
            headers: {
                'X-Requested-With': 'XMLHttpRequest'
            },
            success: function (res) {
                submitBtn.prop('disabled', false);
                if (!isCardBtn) submitBtn.html(originalBtnHtml);

                if (res && res.success) {
                    // Update Header Cart Badge & Total
                    updateHeaderCart(res.cartItemCount, res.cartTotal);

                    // Portal animasyonu: sepete uçan ürün + sepet zıplaması + alt toast
                    if (window.veloCartFly) { window.veloCartFly(submitBtn[0]); }

                    if (window.veloToast) {
                        window.veloToast(quantity + ' adet ' + (res.productNumber || 'ürün') + ' sepete eklendi');
                    } else {
                        // Quick success animation on button
                        submitBtn.addClass('btn-success').removeClass('btn-primary btn-accent');
                        setTimeout(function () {
                            submitBtn.removeClass('btn-success').addClass('btn-primary btn-accent');
                        }, 1200);
                    }

                    // SweetAlert2 Toast with direct "Sepete Git" action (portal toast yoksa)
                    if (!window.veloToast && typeof Swal !== 'undefined') {
                        Swal.fire({
                            toast: true,
                            position: 'top-end',
                            icon: 'success',
                            title: res.message || 'Ürün sepete eklendi!',
                            html: `
                                <div class="d-flex justify-content-between align-items-center mt-2 pt-1 border-top">
                                    <span class="small text-muted">${res.brandName || ''} - ${res.productNumber || ''}</span>
                                    <a href="/Cart" class="btn btn-sm btn-primary rounded-pill px-2.5 py-0.5 text-xs text-white text-decoration-none fw-bold">
                                        Sepete Git <i class="fas fa-arrow-right ms-1"></i>
                                    </a>
                                </div>
                            `,
                            showConfirmButton: false,
                            timer: 4000,
                            timerProgressBar: true
                        });
                    }
                } else {
                    var errorMsg = res && res.message ? res.message : 'Ürün sepete eklenemedi.';
                    if (typeof Swal !== 'undefined') {
                        Swal.fire({
                            icon: 'warning',
                            title: 'Sepete Eklenemedi',
                            text: errorMsg,
                            confirmButtonColor: '#0054A6'
                        });
                    } else {
                        alert(errorMsg);
                    }
                }
            },
            error: function (xhr) {
                submitBtn.prop('disabled', false);
                if (!isCardBtn) submitBtn.html(originalBtnHtml);

                if (xhr.status === 401) {
                    // Not logged in
                    if (typeof Swal !== 'undefined') {
                        Swal.fire({
                            icon: 'info',
                            title: 'Oturum Açın',
                            text: 'Sepete ürün ekleyebilmek için lütfen giriş yapınız.',
                            showCancelButton: true,
                            confirmButtonText: 'Giriş Yap',
                            cancelButtonText: 'Kapat',
                            confirmButtonColor: '#0054A6'
                        }).then(function (result) {
                            if (result.isConfirmed) {
                                window.location.href = '/Account/Login?returnUrl=' + encodeURIComponent(window.location.pathname + window.location.search);
                            }
                        });
                    } else {
                        window.location.href = '/Account/Login';
                    }
                } else {
                    if (typeof Swal !== 'undefined') {
                        Swal.fire({
                            toast: true,
                            position: 'top-end',
                            icon: 'error',
                            title: 'Bir hata oluştu. Lütfen tekrar deneyiniz.',
                            showConfirmButton: false,
                            timer: 3000
                        });
                    } else {
                        alert('İşlem gerçekleştirilemedi.');
                    }
                }
            }
        });
    });

    // Function to animate and update header cart badge & total
    function updateHeaderCart(count, totalText) {
        var badge = $('.header-cart-badge');
        var totalEl = $('.header-cart-total');
        var link = $('.header-cart-link, #header-cart-btn');

        if (count !== undefined) {
            badge.text(count);
            if (count > 0) {
                badge.removeClass('d-none');
            } else {
                badge.addClass('d-none');
            }
        }

        if (totalText) {
            totalEl.text(totalText);
        }

        // Trigger bounce animation on icon
        link.find('.header-cart-icon').addClass('cart-bounce');
        setTimeout(function () {
            link.find('.header-cart-icon').removeClass('cart-bounce');
        }, 600);
    }
});
