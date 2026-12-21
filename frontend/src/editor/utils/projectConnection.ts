import { HubConnectionBuilder, HttpTransportType, LogLevel } from "@microsoft/signalr";
import { MessagePackHubProtocol } from "@microsoft/signalr-protocol-msgpack";
import type { AwarenessIdentityDTO } from "dtolib";

// The names of the messages are also in ProjectHub.cs and IProjectClient.cs of the backend

export type SyncResponse = {
    /** Everything we don't have yet */
    update: Uint8Array;
    /** What the server has, so we can send what is missing there */
    stateVector: Uint8Array;
};

type Handlers = {
    onIdentity: (identity: AwarenessIdentityDTO) => void;
    onUpdate: (update: Uint8Array) => void;
    onAwareness: (update: Uint8Array) => void;
    /** Not called when `start` fails */
    onClose: () => void;
};

/** VITE_WS_URL starts with ws(s), but SignalR wants http(s) and changes it back itself */
export function getHubUrl(wsUrl: string, projectId: string) {
    return `${wsUrl.replace(/^ws/, "http").replace(/\/+$/, "")}/hubs/project?projectId=${encodeURIComponent(projectId)}`;
}

/** The SignalR connection of the editor with one project. What is in the messages is up to `useYjsSync` */
export function createProjectConnection(projectId: string, token: string, handlers: Handlers) {
    const hub = new HubConnectionBuilder()
        .withUrl(getHubUrl(import.meta.env.VITE_WS_URL, projectId), {
            transport: HttpTransportType.WebSockets,
            skipNegotiation: true,
            accessTokenFactory: () => token,
        })
        .withHubProtocol(new MessagePackHubProtocol())
        .configureLogging(LogLevel.Warning)
        .build();
    // Browsers pause timers in background tabs, so this could close a connection that is fine. useYjsSync does its own check
    hub.serverTimeoutInMilliseconds = 24 * 60 * 60 * 1000;

    let started: Promise<void> = Promise.resolve();
    let lastSend: Promise<void> = Promise.resolve();

    // SignalR sends in the order of these calls. When it fails the connection is closed, which onClose is for
    const send = (method: string, message: Uint8Array) => {
        lastSend = hub.send(method, message).catch(() => {});
    };

    // The answer to this can only be sent after the connection is started
    hub.on("ReceiveIdentity", (identity: AwarenessIdentityDTO) => void started.then(() => handlers.onIdentity(identity), () => {}));
    hub.on("ReceiveUpdate", handlers.onUpdate);
    hub.on("ReceiveAwareness", handlers.onAwareness);
    hub.onclose(handlers.onClose);

    return {
        start: () => started = hub.start(),
        sync: (stateVector: Uint8Array) => hub.invoke<SyncResponse>("Sync", stateVector),
        sendUpdate: (update: Uint8Array) => send("SendUpdate", update),
        sendAwareness: (update: Uint8Array) => send("SendAwareness", update),
        /** What was sent before this still arrives */
        close: () => void lastSend.then(() => hub.stop()),
    };
}

export type ProjectConnection = ReturnType<typeof createProjectConnection>;
