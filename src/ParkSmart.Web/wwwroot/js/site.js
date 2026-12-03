document.addEventListener('DOMContentLoaded', () => {
    // Populate client timezone offset for accurate local-to-UTC booking conversion
    const tzFields = document.querySelectorAll('input[name="ClientTimezoneOffsetMinutes"]');
    const offset = new Date().getTimezoneOffset();
    tzFields.forEach(f => f.value = String(offset));

    // Toggle existing vs new vehicle section on Booking Create form
    const useNewCheckbox = document.getElementById('UseNewVehicleToggle');
    const existingGroup = document.getElementById('ExistingVehicleGroup');
    const newGroup = document.getElementById('NewVehicleGroup');
    if (useNewCheckbox && existingGroup && newGroup) {
        const syncVehicleMode = () => {
            if (useNewCheckbox.checked) {
                existingGroup.classList.add('d-none');
                newGroup.classList.remove('d-none');
            } else {
                existingGroup.classList.remove('d-none');
                newGroup.classList.add('d-none');
            }
        };
        useNewCheckbox.addEventListener('change', syncVehicleMode);
        syncVehicleMode();
    }

    // Live fee estimation on Booking Create form
    const slotSelect = document.getElementById('ParkingSlotId');
    const startInput = document.getElementById('StartTimeLocal');
    const endInput = document.getElementById('EndTimeLocal');
    const feeBox = document.getElementById('FeeEstimateBox');
    const hoursEl = document.getElementById('EstimatedHoursValue');
    const amountEl = document.getElementById('EstimatedAmountValue');
    const rateEl = document.getElementById('HourlyRateValue');

    const updateFeeEstimate = async () => {
        if (!slotSelect || !startInput || !endInput || !feeBox) return;
        const slotId = slotSelect.value;
        const startVal = startInput.value;
        const endVal = endInput.value;
        if (!slotId || !startVal || !endVal) return;

        const startDate = new Date(startVal);
        const endDate = new Date(endVal);
        if (isNaN(startDate.getTime()) || isNaN(endDate.getTime()) || endDate <= startDate) {
            if (hoursEl) hoursEl.textContent = '--';
            if (amountEl) amountEl.textContent = 'Invalid time range';
            return;
        }

        try {
            const url = `/api/bookings/estimate?slotId=${encodeURIComponent(slotId)}&start=${encodeURIComponent(startDate.toISOString())}&end=${encodeURIComponent(endDate.toISOString())}`;
            const resp = await fetch(url);
            if (!resp.ok) return;
            const data = await resp.json();
            if (rateEl) rateEl.textContent = `₹${Number(data.hourlyRate).toFixed(2)}/hr`;
            if (hoursEl) hoursEl.textContent = `${Number(data.billableHours).toFixed(1)} hrs`;
            if (amountEl) amountEl.textContent = `₹${Number(data.estimatedAmount).toFixed(2)}`;

            const availBadge = document.getElementById('SlotAvailabilityBadge');
            if (availBadge) {
                if (data.isAvailable) {
                    availBadge.className = 'badge bg-success';
                    availBadge.textContent = 'Slot Available';
                } else {
                    availBadge.className = 'badge bg-danger';
                    availBadge.textContent = 'Unavailable for Selected Window';
                }
            }
        } catch {
            // Keep server-side validation as source of truth
        }
    };

    if (slotSelect && startInput && endInput) {
        slotSelect.addEventListener('change', updateFeeEstimate);
        startInput.addEventListener('change', updateFeeEstimate);
        endInput.addEventListener('change', updateFeeEstimate);
        updateFeeEstimate();
    }
});
