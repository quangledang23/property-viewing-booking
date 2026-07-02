import { useState, useEffect } from "react";
import { api } from "./api";
import "./App.css";

// --- Date / time helpers -----------------------------------------------------
// Slot times from the API are UTC wall-clock strings ("2026-07-06T09:00:00Z").
// We read the clock straight off the string (no timezone conversion) so the grid
// always shows the exact business-hour times the backend reasons about.
const WD = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
const MO = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

const timeOf = (iso) => iso.slice(11, 16); // "09:00"
const dayKeyOf = (iso) => iso.slice(0, 10); // "2026-07-06"

// A local Date pinned to noon avoids any date rollover when we only want labels.
const noon = (dayKey) => {
  const [y, m, d] = dayKey.split("-").map(Number);
  return new Date(y, m - 1, d, 12);
};
const weekdayOf = (dayKey) => WD[noon(dayKey).getDay()];
const shortDateOf = (dayKey) => {
  const d = noon(dayKey);
  return `${MO[d.getMonth()]} ${d.getDate()}, ${d.getFullYear()}`;
};
const fullDateOf = (dayKey) => {
  const d = noon(dayKey);
  return `${WD[d.getDay()]} ${d.getDate()} ${MO[d.getMonth()]} ${d.getFullYear()}`;
};

const toInputDate = (d) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
const initialsOf = (name) =>
  (name || "")
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((w) => w[0].toUpperCase())
    .join("") || "?";
const cityOf = (address) => (address || "").split(",").pop().trim();
const refOf = (id) => `PB-${id.replace(/-/g, "").slice(0, 6).toUpperCase()}`;

const today = new Date();
const inTwoDays = new Date(today.getTime() + 2 * 86_400_000);

// --- Auth persistence --------------------------------------------------------
// Keep the token in localStorage so a page refresh (F5) doesn't sign the user
// out. On load we drop it if the JWT has already expired.
const AUTH_KEY = "pb.auth";

function jwtExpMs(token) {
  try {
    const payload = JSON.parse(atob(token.split(".")[1].replace(/-/g, "+").replace(/_/g, "/")));
    return typeof payload.exp === "number" ? payload.exp * 1000 : null;
  } catch {
    return null;
  }
}

function loadAuth() {
  try {
    const auth = JSON.parse(localStorage.getItem(AUTH_KEY));
    const exp = auth?.token && jwtExpMs(auth.token);
    if (!auth?.token || (exp && exp <= Date.now())) {
      localStorage.removeItem(AUTH_KEY);
      return null;
    }
    return auth;
  } catch {
    return null;
  }
}

// Groups a flat slot list into ordered [{ dayKey, slots }] preserving API order.
function groupByDay(slots) {
  const order = [];
  const byDay = {};
  for (const slot of slots) {
    const key = dayKeyOf(slot.startTime);
    if (!byDay[key]) {
      byDay[key] = [];
      order.push(key);
    }
    byDay[key].push(slot);
  }
  return order.map((dayKey) => ({ dayKey, slots: byDay[dayKey] }));
}

export default function App() {
  const [auth, setAuth] = useState(loadAuth); // { token, userId, email, displayName }
  const [properties, setProperties] = useState([]);
  const [propertyId, setPropertyId] = useState("");
  const [from, setFrom] = useState(toInputDate(today));
  const [to, setTo] = useState(toInputDate(inTwoDays));

  const [result, setResult] = useState(null); // SearchResponse
  const [searching, setSearching] = useState(false);
  const [searchError, setSearchError] = useState(null);

  // The user's own bookings (from GET /api/viewings/mine). Used to mark "your
  // booking" slots in the grid and to know each booking's id for cancelling.
  // Loaded from the API so it survives a page refresh, not just this session.
  const [myBookings, setMyBookings] = useState([]);

  // modal.state: "closed" | "signin" | "form" | "loading" | "success" | "error"
  const [modal, setModal] = useState({ state: "closed" });
  const [email, setEmail] = useState("demo@pb.com");
  const [password, setPassword] = useState("demo123");
  const [signInError, setSignInError] = useState("");

  const runSearch = async (pid, f, t) => {
    if (!pid) return;
    setSearching(true);
    setSearchError(null);
    try {
      const res = await api.search(pid, f, t);
      setResult(res);
    } catch (err) {
      setSearchError(err.message);
      setResult(null);
    } finally {
      setSearching(false);
    }
  };

  // Persist / clear the token so it survives a refresh.
  useEffect(() => {
    if (auth) localStorage.setItem(AUTH_KEY, JSON.stringify(auth));
    else localStorage.removeItem(AUTH_KEY);
  }, [auth]);

  // Whenever the signed-in user changes, (re)load their bookings.
  useEffect(() => {
    if (!auth) {
      setMyBookings([]);
      return;
    }
    let cancelled = false;
    api
      .myBookings(auth.token)
      .then((list) => !cancelled && setMyBookings(list))
      .catch((err) => {
        if (err.status === 401) setAuth(null); // token expired/invalid → sign out
      });
    return () => {
      cancelled = true;
    };
  }, [auth]);

  const reloadMine = async () => {
    if (!auth) return;
    try {
      setMyBookings(await api.myBookings(auth.token));
    } catch (err) {
      if (err.status === 401) setAuth(null);
    }
  };

  // Load the property list, default to the first, and show its availability.
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const list = await api.properties();
        if (cancelled || !list?.length) return;
        setProperties(list);
        setPropertyId(list[0].id);
        runSearch(list[0].id, from, to);
      } catch (err) {
        if (!cancelled) setSearchError(err.message);
      }
    })();
    return () => {
      cancelled = true;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const propOf = (id) => properties.find((p) => p.id === id);
  const propName = (id) => propOf(id)?.name ?? id;

  // Availability grid, derived from the last search result.
  const gridPropertyId = result?.propertyId ?? propertyId;
  // Map "<propertyId>|<startTime>" -> the user's booking, so we can flag their
  // own slots and know the booking id to cancel.
  const myByKey = new Map(myBookings.map((b) => [`${b.propertyId}|${b.startTime}`, b]));
  const days = groupByDay(result?.slots ?? []).map(({ dayKey, slots }) => {
    const cells = slots.map((slot) => {
      const booking = myByKey.get(`${gridPropertyId}|${slot.startTime}`);
      const status = booking ? "mine" : slot.isAvailable ? "available" : "booked";
      return { slot, time: timeOf(slot.startTime), status, booking };
    });
    const availCount = cells.filter((c) => c.status === "available").length;
    return {
      dayKey,
      weekday: weekdayOf(dayKey),
      dateLabel: shortDateOf(dayKey),
      availCount,
      cells,
    };
  });
  const hasDays = days.length > 0;
  const totalOpen = days.reduce((sum, d) => sum + d.availCount, 0);
  const summaryLabel = hasDays
    ? `${propName(gridPropertyId)}  ·  ${days.length} ${days.length === 1 ? "day" : "days"}  ·  30-min slots  ·  ${totalOpen} available`
    : "Adjust your dates to see availability";

  // --- Actions ---------------------------------------------------------------
  const closeModal = () => {
    setModal({ state: "closed" });
    setSignInError("");
  };

  // A cell is either bookable (available) or the user's own (offer to cancel).
  const openCell = (cell) => {
    setSignInError("");
    if (cell.status === "mine") {
      setModal({ state: "cancel", slot: cell.slot, booking: cell.booking });
    } else if (!auth) {
      setModal({ state: "signin", intent: "book", slot: cell.slot });
    } else {
      setModal({ state: "form", slot: cell.slot });
    }
  };

  const openHeaderSignIn = () => {
    setSignInError("");
    setModal({ state: "signin", intent: "auth" });
  };

  const doSignIn = async () => {
    setSignInError("");
    try {
      const res = await api.login(email.trim(), password);
      setAuth(res);
      setPassword("");
      if (modal.intent === "book" && modal.slot) setModal({ state: "form", slot: modal.slot });
      else closeModal();
    } catch (err) {
      setSignInError(err.message);
    }
  };

  const signOut = () => {
    setAuth(null);
    setMyBookings([]);
    closeModal();
  };

  const confirmBooking = async () => {
    if (!auth || modal.state !== "form" || !modal.slot) return;
    const slot = modal.slot;
    setModal({ state: "loading", slot });
    try {
      const booking = await api.book(gridPropertyId, slot.startTime, auth.token);
      setModal({ state: "success", slot, booking });
      reloadMine(); // so the slot now shows as "your booking"
      runSearch(gridPropertyId, from, to); // refresh availability
    } catch (err) {
      if (err.status === 401) {
        setAuth(null);
        setModal({ state: "signin", intent: "book", slot });
      } else if (err.code === "SlotAlreadyBooked") {
        setModal({ state: "error", slot, errorType: "taken" });
        runSearch(gridPropertyId, from, to); // someone else took it — refresh
      } else {
        // Includes the per-user cap (TooManyActiveBookings): show the API message.
        setModal({ state: "error", slot, errorType: "generic", message: err.message });
      }
    }
  };

  const confirmCancel = async () => {
    if (!auth || modal.state !== "cancel" || !modal.booking) return;
    const { slot, booking } = modal;
    setModal({ state: "cancelLoading", slot, booking });
    try {
      await api.cancel(booking.id, auth.token);
      setModal({ state: "cancelled", slot });
      reloadMine();
      runSearch(gridPropertyId, from, to); // the slot is free again
    } catch (err) {
      if (err.status === 401) {
        setAuth(null);
        closeModal();
      } else {
        // 404 means it's already gone — treat as done and refresh.
        setModal({ state: "cancelled", slot });
        reloadMine();
        runSearch(gridPropertyId, from, to);
      }
    }
  };

  return (
    <div className="vv-root">
      <Header auth={auth} onSignIn={openHeaderSignIn} onSignOut={signOut} />

      <main className="vv-main">
        <div>
          <h1 className="vv-title">Find a viewing</h1>
          <p className="vv-subtitle">
            Choose a time that suits you. Pick a property and dates to see open 30-minute viewing
            slots, then tap a time to book.
          </p>
        </div>

        <div className="vv-search">
          <div className="vv-field-property">
            <div className="vv-label">Property</div>
            <select
              className="vv-control"
              value={propertyId}
              onChange={(e) => setPropertyId(e.target.value)}
            >
              {properties.length === 0 && <option value="">Loading properties…</option>}
              {properties.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name} · {cityOf(p.address)}
                </option>
              ))}
            </select>
          </div>
          <div className="vv-field-date">
            <div className="vv-label">From</div>
            <input
              type="date"
              className="vv-control"
              value={from}
              onChange={(e) => setFrom(e.target.value)}
            />
          </div>
          <div className="vv-field-date">
            <div className="vv-label">To</div>
            <input
              type="date"
              className="vv-control"
              value={to}
              onChange={(e) => setTo(e.target.value)}
            />
          </div>
          <button
            type="button"
            className="vv-search-btn"
            disabled={searching || !propertyId}
            onClick={() => runSearch(propertyId, from, to)}
          >
            {searching ? "Searching…" : "Search slots"}
          </button>
        </div>

        <div className="vv-summary-row">
          <div className="vv-summary">{summaryLabel}</div>
          <div className="vv-legend">
            <div className="vv-legend-item">
              <span className="vv-swatch avail" />
              Available
            </div>
            <div className="vv-legend-item">
              <span className="vv-swatch booked" />
              Booked
            </div>
            <div className="vv-legend-item">
              <span className="vv-swatch mine" />
              Your booking
            </div>
          </div>
        </div>

        {searchError && (
          <div className="vv-panel">
            <div className="vv-panel-icon">!</div>
            <div className="vv-panel-title">Couldn’t load availability</div>
            <div className="vv-panel-sub">{searchError}</div>
          </div>
        )}

        {!searchError && hasDays && (
          <div className="vv-days">
            {days.map((day) => (
              <DayCard key={day.dayKey} day={day} onPick={openCell} />
            ))}
          </div>
        )}

        {!searchError && !hasDays && result && (
          <div className="vv-panel">
            <div className="vv-panel-icon">📅</div>
            <div className="vv-panel-title">No viewings available in this range</div>
            <div className="vv-panel-sub">
              Try different dates — check that your “From” date is on or before your “To” date, then
              search again.
            </div>
          </div>
        )}
      </main>

      {modal.state !== "closed" && (
        <Modal
          modal={modal}
          auth={auth}
          propertyName={propName(gridPropertyId)}
          email={email}
          password={password}
          signInError={signInError}
          onEmail={setEmail}
          onPassword={setPassword}
          onClose={closeModal}
          onSignIn={doSignIn}
          onConfirm={confirmBooking}
          onCancelConfirm={confirmCancel}
          onErrorPrimary={() =>
            modal.errorType === "generic" && modal.slot
              ? setModal({ state: "form", slot: modal.slot })
              : closeModal()
          }
        />
      )}
    </div>
  );
}

function Header({ auth, onSignIn, onSignOut }) {
  return (
    <header className="vv-header">
      <div className="vv-header-inner">
        <div className="vv-brand">
          <div className="vv-logo">V</div>
          <div>
            <div className="vv-brand-name">
              View<span className="accent">ly</span>
            </div>
            <div className="vv-brand-sub">Book a property viewing</div>
          </div>
        </div>

        {auth ? (
          <div style={{ display: "flex", alignItems: "center", gap: 10 }}>
            <div className="vv-user-chip">
              <div className="vv-avatar">{initialsOf(auth.displayName)}</div>
              <div>
                <div className="vv-user-name">{auth.displayName}</div>
                <div className="vv-user-email">{auth.email}</div>
              </div>
            </div>
            <button type="button" className="vv-btn-outline" onClick={onSignOut}>
              Sign out
            </button>
          </div>
        ) : (
          <button type="button" className="vv-btn-primary" onClick={onSignIn}>
            Sign in
          </button>
        )}
      </div>
    </header>
  );
}

function DayCard({ day, onPick }) {
  return (
    <div className="vv-day-card">
      <div className="vv-day-head">
        <div>
          <div className="vv-day-weekday">{day.weekday}</div>
          <div className="vv-day-date">{day.dateLabel}</div>
        </div>
        <div className="vv-day-badge">{day.availCount} open</div>
      </div>

      {day.cells.some((c) => c.status !== "booked") ? (
        <div className="vv-cells">
          {day.cells.map((cell) =>
            cell.status === "available" ? (
              <button
                key={cell.slot.startTime}
                type="button"
                className="vv-slot available"
                onClick={() => onPick(cell)}
              >
                {cell.time}
              </button>
            ) : cell.status === "mine" ? (
              <button
                key={cell.slot.startTime}
                type="button"
                className="vv-slot mine"
                title="Your booking — click to cancel"
                onClick={() => onPick(cell)}
              >
                {cell.time} ✓
              </button>
            ) : (
              <div key={cell.slot.startTime} className="vv-slot booked">
                {cell.time}
              </div>
            )
          )}
        </div>
      ) : (
        <div className="vv-day-empty">
          <div className="vv-day-empty-icon">◔</div>
          <div className="vv-day-empty-title">Fully booked</div>
          <div className="vv-day-empty-sub">No open slots on this day</div>
        </div>
      )}
    </div>
  );
}

function Modal({
  modal,
  auth,
  propertyName,
  email,
  password,
  signInError,
  onEmail,
  onPassword,
  onClose,
  onSignIn,
  onConfirm,
  onCancelConfirm,
  onErrorPrimary,
}) {
  const slot = modal.slot;

  return (
    <div className="vv-overlay" onClick={onClose}>
      <div className="vv-modal" role="dialog" onClick={(e) => e.stopPropagation()}>
        {(modal.state === "cancel" || modal.state === "cancelLoading") && (
          <CancelBody
            modal={modal}
            slot={slot}
            propertyName={propertyName}
            onClose={onClose}
            onConfirm={onCancelConfirm}
          />
        )}

        {modal.state === "cancelled" && (
          <div className="vv-result">
            <div className="vv-result-center">
              <div className="vv-result-icon success">✓</div>
              <div className="vv-result-title">Viewing cancelled</div>
              <div className="vv-result-sub">Your slot has been released and is open again.</div>
            </div>
            <div className="vv-result-actions">
              <button type="button" className="vv-btn-cta vv-btn-full" onClick={onClose}>
                Done
              </button>
            </div>
          </div>
        )}

        {modal.state === "signin" && (
          <SignInBody
            modal={modal}
            slot={slot}
            email={email}
            password={password}
            signInError={signInError}
            onEmail={onEmail}
            onPassword={onPassword}
            onClose={onClose}
            onSignIn={onSignIn}
          />
        )}

        {(modal.state === "form" || modal.state === "loading") && (
          <BookingFormBody
            modal={modal}
            slot={slot}
            auth={auth}
            propertyName={propertyName}
            onClose={onClose}
            onConfirm={onConfirm}
          />
        )}

        {modal.state === "success" && (
          <SuccessBody
            booking={modal.booking}
            auth={auth}
            propertyName={propertyName}
            onClose={onClose}
          />
        )}

        {modal.state === "error" && (
          <ErrorBody modal={modal} onClose={onClose} onErrorPrimary={onErrorPrimary} />
        )}
      </div>
    </div>
  );
}

function SignInBody({
  modal,
  slot,
  email,
  password,
  signInError,
  onEmail,
  onPassword,
  onClose,
  onSignIn,
}) {
  const subtitle =
    modal.intent === "book" && slot
      ? `Sign in to confirm your ${timeOf(slot.startTime)} viewing.`
      : "Sign in to book and manage your viewings.";
  return (
    <>
      <div className="vv-modal-head">
        <div>
          <div className="vv-modal-title">Sign in to book</div>
          <div className="vv-modal-sub">{subtitle}</div>
        </div>
        <button type="button" className="vv-close" onClick={onClose}>
          ×
        </button>
      </div>
      <form
        className="vv-modal-body"
        onSubmit={(e) => {
          e.preventDefault();
          onSignIn();
        }}
      >
        <div>
          <div className="vv-label">Email</div>
          <input
            type="email"
            className="vv-control"
            value={email}
            onChange={(e) => onEmail(e.target.value)}
            placeholder="you@example.com"
          />
        </div>
        <div>
          <div className="vv-label">Password</div>
          <input
            type="password"
            className="vv-control"
            value={password}
            onChange={(e) => onPassword(e.target.value)}
            placeholder="••••••••"
          />
        </div>
        {signInError && <div className="vv-error-box">{signInError}</div>}
        <div className="vv-hint-box">
          <span style={{ fontSize: 15 }}>💡</span>
          <span>
            Demo login: <b>demo@pb.com</b> / <b>demo123</b>
          </span>
        </div>
        <button type="submit" className="vv-btn-cta vv-btn-full" style={{ marginBottom: 20 }}>
          Sign in
        </button>
      </form>
    </>
  );
}

function BookingFormBody({ modal, slot, auth, propertyName, onClose, onConfirm }) {
  const loading = modal.state === "loading";
  return (
    <>
      <div className="vv-modal-head">
        <div>
          <div className="vv-modal-title">Book a viewing</div>
          <div className="vv-modal-sub">30-minute property viewing</div>
        </div>
        <button type="button" className="vv-close" onClick={onClose}>
          ×
        </button>
      </div>
      <div className="vv-modal-body">
        <div className="vv-row">
          <div>
            <div className="vv-label">Property</div>
            <div className="vv-readonly">{propertyName}</div>
          </div>
          <div>
            <div className="vv-label">Start time</div>
            <div className="vv-readonly">{timeOf(slot.startTime)}</div>
          </div>
        </div>
        <div>
          <div className="vv-label">Date</div>
          <div className="vv-readonly muted">{fullDateOf(dayKeyOf(slot.startTime))}</div>
        </div>
        <div className="vv-booking-as">
          <div className="vv-avatar">{initialsOf(auth?.displayName)}</div>
          <div>
            <div className="vv-booking-as-label">Booking as</div>
            <div className="vv-booking-as-name">
              {auth?.displayName} · {auth?.email}
            </div>
          </div>
        </div>
        <div className="vv-fineprint">Viewings run 09:00–20:00, 30-minute each.</div>
      </div>
      <div className="vv-modal-actions">
        <button type="button" className="vv-btn-ghost" disabled={loading} onClick={onClose}>
          Cancel
        </button>
        <button type="button" className="vv-btn-cta" disabled={loading} onClick={onConfirm}>
          {loading ? (
            <>
              <span className="vv-spinner" />
              Booking…
            </>
          ) : (
            "Confirm booking"
          )}
        </button>
      </div>
    </>
  );
}

function CancelBody({ modal, slot, propertyName, onClose, onConfirm }) {
  const loading = modal.state === "cancelLoading";
  const timeLabel = `${timeOf(slot.startTime)}–${timeOf(modal.booking?.endTime ?? slot.endTime)}`;
  return (
    <>
      <div className="vv-modal-head">
        <div>
          <div className="vv-modal-title">Cancel this viewing?</div>
          <div className="vv-modal-sub">This frees the slot for other viewers.</div>
        </div>
        <button type="button" className="vv-close" onClick={onClose}>
          ×
        </button>
      </div>
      <div className="vv-modal-body">
        <div className="vv-row">
          <div>
            <div className="vv-label">Property</div>
            <div className="vv-readonly">{propertyName}</div>
          </div>
          <div>
            <div className="vv-label">Time</div>
            <div className="vv-readonly">{timeLabel}</div>
          </div>
        </div>
        <div>
          <div className="vv-label">Date</div>
          <div className="vv-readonly muted">{fullDateOf(dayKeyOf(slot.startTime))}</div>
        </div>
      </div>
      <div className="vv-modal-actions">
        <button type="button" className="vv-btn-ghost" disabled={loading} onClick={onClose}>
          Keep booking
        </button>
        <button type="button" className="vv-btn-danger" disabled={loading} onClick={onConfirm}>
          {loading ? (
            <>
              <span className="vv-spinner" />
              Cancelling…
            </>
          ) : (
            "Cancel viewing"
          )}
        </button>
      </div>
    </>
  );
}

function SuccessBody({ booking, auth, propertyName, onClose }) {
  const timeLabel = `${timeOf(booking.startTime)}–${timeOf(booking.endTime)}`;
  return (
    <div className="vv-result">
      <div className="vv-result-center">
        <div className="vv-result-icon success">✓</div>
        <div className="vv-result-title">Your viewing is booked!</div>
        <div className="vv-result-sub">We’ve reserved your slot and sent a confirmation email.</div>
      </div>
      <div className="vv-detail-table">
        <DetailRow label="Property" value={propertyName} />
        <DetailRow label="Viewer" value={auth?.displayName ?? "—"} />
        <DetailRow label="Date" value={fullDateOf(dayKeyOf(booking.startTime))} />
        <DetailRow label="Time" value={timeLabel} />
        <DetailRow label="Reference" value={refOf(booking.id)} isRef />
      </div>
      <div className="vv-result-actions">
        <button type="button" className="vv-btn-ghost" onClick={onClose}>
          Book another
        </button>
        <button type="button" className="vv-btn-cta" onClick={onClose}>
          Done
        </button>
      </div>
    </div>
  );
}

function ErrorBody({ modal, onClose, onErrorPrimary }) {
  const taken = modal.errorType === "taken";
  const title = taken ? "Slot just taken" : "Couldn’t book this slot";
  const message = taken
    ? "Someone booked this time a moment ago. Head back and pick another slot that suits you."
    : modal.message || "Something went wrong while booking. Please try again.";
  const primaryLabel = taken ? "Choose another slot" : "Try again";
  return (
    <div className="vv-result">
      <div className="vv-result-center">
        <div className="vv-result-icon error">!</div>
        <div className="vv-result-title">{title}</div>
        <div className="vv-result-sub error">{message}</div>
      </div>
      <div className="vv-result-actions">
        <button type="button" className="vv-btn-ghost" onClick={onClose}>
          Close
        </button>
        <button type="button" className="vv-btn-cta" onClick={onErrorPrimary}>
          {primaryLabel}
        </button>
      </div>
    </div>
  );
}

function DetailRow({ label, value, isRef }) {
  return (
    <div className="vv-detail-row">
      <span className="vv-detail-label">{label}</span>
      <span className={`vv-detail-value${isRef ? " ref" : ""}`}>{value}</span>
    </div>
  );
}
