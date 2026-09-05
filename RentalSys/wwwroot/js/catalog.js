window.RentalCatalog = {
    getToken: function () {
        var el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    },

    toDateStr: function (d) {
        var y = d.getFullYear();
        var m = String(d.getMonth() + 1).padStart(2, '0');
        var day = String(d.getDate()).padStart(2, '0');
        return y + '-' + m + '-' + day;
    },

    setCartBadge: function (count) {
        document.querySelectorAll('.cart-badge').forEach(function (b) {
            b.textContent = count;
            b.style.display = count > 0 ? 'inline' : 'none';
        });
    },

    toast: function (message, isError) {
        var container = document.getElementById('toastContainer');
        if (!container) {
            container = document.createElement('div');
            container.id = 'toastContainer';
            container.className = 'position-fixed bottom-0 end-0 p-3';
            container.style.zIndex = '1080';
            document.body.appendChild(container);
        }
        var el = document.createElement('div');
        el.className = 'toast align-items-center text-white border-0 ' + (isError ? 'bg-danger' : 'bg-success');
        el.setAttribute('role', 'alert');
        el.innerHTML = '<div class="d-flex"><div class="toast-body">' + message + '</div>' +
            '<button type="button" class="btn-close btn-close-white me-2 m-auto" data-bs-dismiss="toast"></button></div>';
        container.appendChild(el);
        var toast = new bootstrap.Toast(el, { delay: 2500 });
        toast.show();
        el.addEventListener('hidden.bs.toast', function () { el.remove(); });
    },

    addToCart: function (propertyId, start, end, units, notes, onDone) {
        var startVal = start ? this.toDateStr(start) : this.toDateStr(new Date());
        var endVal = end ? this.toDateStr(end) : this.toDateStr(new Date(Date.now() + 86400000));
        $.ajax({
            url: '/Cart/Add',
            type: 'POST',
            data: { propertyId: propertyId, startDate: startVal, endDate: endVal, units: units || 1, notes: notes || '' },
            headers: { 'RequestVerificationToken': this.getToken() },
            success: function (res) {
                if (res && res.success) {
                    RentalCatalog.setCartBadge(res.count);
                    if (onDone) onDone(res);
                    else RentalCatalog.toast('Added to cart.');
                } else {
                    RentalCatalog.toast((res && res.error) || 'Unable to add to cart.', true);
                }
            },
            error: function () { RentalCatalog.toast('Unable to add to cart.', true); }
        });
    },

    toggleWishlist: function (propertyId, btn) {
        var active = btn.getAttribute('data-active') === 'true';
        var url = active ? '/Wishlist/Remove' : '/Wishlist/Add';
        $.ajax({
            url: url,
            type: 'POST',
            data: { propertyId: propertyId },
            headers: { 'RequestVerificationToken': this.getToken() },
            success: function (res) {
                if (res && res.success) {
                    btn.setAttribute('data-active', (!active).toString());
                    var icon = btn.querySelector('i');
                    if (icon) icon.className = active ? 'bi bi-heart' : 'bi bi-heart-fill text-danger';
                    document.querySelectorAll('.wishlist-toggle[data-property-id="' + propertyId + '"]').forEach(function (other) {
                        other.setAttribute('data-active', (!active).toString());
                        var otherIcon = other.querySelector('i');
                        if (otherIcon) otherIcon.className = active ? 'bi bi-heart' : 'bi bi-heart-fill text-danger';
                    });
                    RentalCatalog.toast(active ? 'Removed from wishlist.' : 'Added to wishlist.');
                } else {
                    RentalCatalog.toast((res && res.error) || 'Unable to update wishlist.', true);
                }
            },
            error: function () {
                RentalCatalog.toast('Please sign in to use your wishlist.', true);
                setTimeout(function () { window.location = '/Account/Login'; }, 1200);
            }
        });
    }
};