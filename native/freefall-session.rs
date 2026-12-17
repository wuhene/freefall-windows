//! WPF lifetime adapter. Capture, owner proof, WebSocket framing, input, user
//! takeover and key release all belong to the upstream Windows client.
use freefall_client_core::{Client, ClientConfig, fakes, protocol::Mode, transport::WsTransport};
use freefall_windows::{CLIENT_NAME, win};
use std::io;
use std::sync::mpsc;
use std::time::{Duration, Instant};

fn run() -> Result<(), String> {
    let mut lines = io::stdin().lines();
    let mut next = || lines.next().ok_or("missing launch parameters")?.map_err(|e| e.to_string());
    let url = next()?;
    let token = next()?;
    if token.len() != 64 || !token.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err("missing session proof".into());
    }
    let mut cfg = ClientConfig::new(CLIENT_NAME);
    cfg.owner_token = Some(token);
    let mode = next()?;
    let fixture = next()? == "fixture";
    cfg.mode = match mode.as_str() {
        "preview" => Mode::DryRun,
        "drive" | "autonomous" => Mode::Drive,
        _ => return Err("missing mode selection".into()),
    };
    cfg.drive_consent = mode == "drive" || mode == "autonomous";
    if mode == "autonomous" {
        cfg.confirm = freefall_client_core::safety::ConfirmPolicy::Approve;
    }
    drop(lines);
    let transport = WsTransport::connect(&url, Duration::from_secs(6))?;
    let backends = if fixture {
        fakes::backends(None).0
    } else {
        win::init()?;
        win::backends(None, false)?
    };
    let mut client = Client::new(cfg, transport, backends);
    if !fixture {
        let hooks = win::monitor::Monitor::start()?;
        client.set_user_monitor(Box::new(move || hooks.drain()));
    }
    client.start(Duration::from_secs(8))?;
    let (stop, control) = mpsc::channel();
    std::thread::spawn(move || {
        let _ = io::stdin().read_line(&mut String::new());
        let _ = stop.send(());
    });
    let mut next_frame = Instant::now();
    while !client.stopped() && matches!(control.try_recv(), Err(mpsc::TryRecvError::Empty)) {
        client.poll_user()?;
        if client.stopped() { break; }
        if Instant::now() >= next_frame {
            client.capture_once()?;
            next_frame = Instant::now() + Duration::from_secs(1);
        }
        client.pump(Duration::from_millis(40))?;
        client.results.clear();
        client.labels.clear();
        client.log.clear();
        client.said.clear();
    }
    client.release_input();
    Ok(())
}

fn main() {
    if let Err(error) = run() {
        eprintln!("{error}");
        std::process::exit(1);
    }
}
