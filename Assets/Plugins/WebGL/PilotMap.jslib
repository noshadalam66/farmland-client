mergeInto(LibraryManager.library, {
  $FarmlandPilotMap: {
    result: 0,
    selected: null,
    dialog: null,
    listener: null,
    marker: null,
    script: null,
    timer: null,
    authFailure: null,
    close: function (result) {
      clearTimeout(this.timer);
      if (this.script) this.script.remove();
      this.script = null;
      if (this.authFailure && window.gm_authFailure === this.authFailure) {
        window.gm_authFailure = this.previousAuthFailure;
      }
      this.authFailure = null;
      if (this.listener) this.listener.remove();
      if (this.marker) this.marker.setMap(null);
      this.listener = null;
      this.marker = null;
      if (this.dialog) this.dialog.remove();
      this.dialog = null;
      this.result = result;
    }
  },

  FarmlandMapOpen__deps: ['$FarmlandPilotMap'],
  FarmlandMapOpen: function (keyPointer, sideMeters) {
    var state = FarmlandPilotMap;
    state.close(0);
    state.selected = null;

    var dialog = document.createElement('dialog');
    dialog.setAttribute('aria-label', 'Choose pilot world center');
    Object.assign(dialog.style, { width: 'min(90vw, 760px)', padding: '16px', color: '#18251c' });
    var drawBoundary = sideMeters === 0;
    var firstCorner = null;
    var instructions = document.createElement('p');
    instructions.textContent = drawBoundary
      ? 'Select two opposite corners to size a square world. The outline is the area that will be generated.'
      : 'Select the center of the terrain area. The outline previews the selected size.';
    var searchForm = document.createElement('form');
    var place = document.createElement('input');
    place.type = 'search';
    place.maxLength = 120;
    place.placeholder = 'City or region';
    place.setAttribute('aria-label', 'Search for a city or region');
    var search = document.createElement('button');
    search.type = 'submit';
    search.textContent = 'Search';
    place.disabled = search.disabled = true;
    var searchStatus = document.createElement('p');
    searchStatus.setAttribute('aria-live', 'polite');
    searchForm.append(place, search, searchStatus);
    var mapElement = document.createElement('div');
    mapElement.style.height = 'min(58vh, 480px)';
    var status = document.createElement('p');
    status.setAttribute('aria-live', 'polite');
    status.textContent = 'Loading map…';
    var confirm = document.createElement('button');
    confirm.textContent = drawBoundary ? 'Use this boundary' : 'Use this location';
    confirm.disabled = true;
    var cancel = document.createElement('button');
    cancel.textContent = 'Cancel';
    dialog.append(instructions, searchForm, mapElement, status, confirm, cancel);
    document.body.appendChild(dialog);
    state.dialog = dialog;
    cancel.onclick = function () { state.close(2); };
    dialog.addEventListener('cancel', function (event) {
      event.preventDefault();
      state.close(2);
    });
    confirm.onclick = function () {
      if (state.selected) state.close(1);
    };
    var fail = function () {
      if (state.dialog === dialog) state.close(3);
    };
    state.previousAuthFailure = window.gm_authFailure;
    state.authFailure = function () {
      fail();
      if (typeof state.previousAuthFailure === 'function') state.previousAuthFailure();
    };
    window.gm_authFailure = state.authFailure;

    var render = function () {
      if (state.dialog !== dialog) return;
      clearTimeout(state.timer);
      try {
        var map = new google.maps.Map(mapElement, {
          center: { lat: 37.7598, lng: -122.499 },
          zoom: 13,
          streetViewControl: false,
          mapTypeControl: false,
          fullscreenControl: false,
          clickableIcons: false
        });
        state.marker = new google.maps.Rectangle({
          map: map,
          fillColor: '#1978ad',
          fillOpacity: 0.18,
          strokeColor: '#1978ad',
          strokeWeight: 2,
          clickable: false,
          visible: false
        });
        if (typeof google.maps.Geocoder === 'function') {
          var geocoder = new google.maps.Geocoder();
          place.disabled = search.disabled = false;
          searchForm.addEventListener('submit', function (event) {
            event.preventDefault();
            var address = place.value.trim();
            if (!address || search.disabled) return;

            search.disabled = true;
            searchStatus.textContent = 'Searching…';
            geocoder.geocode({ address: address }, function (results, code) {
              if (state.dialog !== dialog) return;
              search.disabled = false;
              if (code === 'OK' && results && results.length && results[0].geometry) {
                var geometry = results[0].geometry;
                if (geometry.viewport) map.fitBounds(geometry.viewport);
                else map.panTo(geometry.location);
                searchStatus.textContent = 'Select a point on the map to use it.';
              } else {
                searchStatus.textContent = code === 'ZERO_RESULTS'
                  ? 'No place found. Try a city or region.'
                  : 'Search unavailable. You can still choose a point on the map.';
              }
            });
          });
        } else {
          searchStatus.textContent = 'Search unavailable. Choose a point on the map.';
        }
        status.textContent = drawBoundary ? 'Select the first corner.' : 'No location selected.';
        state.listener = map.addListener('click', function (event) {
          if (!event.latLng) return;
          var lat = event.latLng.lat();
          var lng = event.latLng.lng();
          if (!(lat >= -80 && lat <= 80 && lng >= -180 && lng < 180)) {
            state.selected = null;
            state.marker.setVisible(false);
            confirm.disabled = true;
            status.textContent = 'That location is outside the supported coordinate range.';
            return;
          }
          var width = sideMeters;
          if (drawBoundary) {
            if (!firstCorner || state.selected) {
              firstCorner = { lat: lat, lng: lng };
              state.selected = null;
              state.marker.setVisible(false);
              confirm.disabled = true;
              status.textContent = 'Select the opposite corner.';
              return;
            }

            var centerLat = (lat + firstCorner.lat) / 2;
            var longitudeDelta = (lng - firstCorner.lng + 540) % 360 - 180;
            var latDistance = Math.abs(lat - firstCorner.lat) * 111320;
            var lonDistance = Math.abs(longitudeDelta) * 111320 * Math.cos(centerLat * Math.PI / 180);
            width = Math.round(Math.max(latDistance, lonDistance));
            if (width < 500 || width > 3000) {
              status.textContent = 'Choose an opposite corner 500–3000 metres away along at least one axis.';
              return;
            }
            lat = centerLat;
            lng = (firstCorner.lng + longitudeDelta / 2 + 540) % 360 - 180;
          }
          state.selected = { lat: lat, lng: lng, width: drawBoundary ? width : 0 };
          // Approximate the worker's square projected area in geographic coordinates.
          var halfSideDegrees = width / 2 / 111320;
          var halfWidthDegrees = halfSideDegrees / Math.cos(lat * Math.PI / 180);
          var wrapLongitude = function (degrees) { return (degrees + 540) % 360 - 180; };
          state.marker.setBounds({
            north: lat + halfSideDegrees,
            south: lat - halfSideDegrees,
            west: wrapLongitude(lng - halfWidthDegrees),
            east: wrapLongitude(lng + halfWidthDegrees)
          });
          state.marker.setVisible(true);
          status.textContent = lat.toFixed(6) + ', ' + lng.toFixed(6) + ' · ' + (width * width / 1000000).toFixed(3).replace(/\.?0+$/, '') + ' km²';
          confirm.disabled = false;
        });
      } catch (error) {
        fail();
      }
    };

    try {
      dialog.showModal();
      if (window.google && window.google.maps && window.google.maps.Map) {
        render();
        return;
      }
      var script = document.createElement('script');
      script.async = true;
      state.script = script;
      script.src = 'https://maps.googleapis.com/maps/api/js?key=' + encodeURIComponent(UTF8ToString(keyPointer));
      script.onload = render;
      script.onerror = fail;
      state.timer = setTimeout(fail, 15000);
      document.head.appendChild(script);
    } catch (error) {
      fail();
    }
  },

  FarmlandMapRead__deps: ['$FarmlandPilotMap'],
  FarmlandMapRead: function (latitude, longitude, sideMeters) {
    var state = FarmlandPilotMap;
    var result = state.result;
    if (result === 1 && state.selected) {
      HEAPF64[latitude >> 3] = state.selected.lat;
      HEAPF64[longitude >> 3] = state.selected.lng;
      HEAP32[sideMeters >> 2] = state.selected.width;
    }
    state.result = 0;
    if (result !== 0) state.selected = null;
    return result;
  },

  FarmlandMapClose__deps: ['$FarmlandPilotMap'],
  FarmlandMapClose: function () {
    FarmlandPilotMap.close(0);
    FarmlandPilotMap.selected = null;
  }
});
