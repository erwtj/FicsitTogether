import { useSyncExternalStore } from "react";
import { Panel } from "@xyflow/react";
import type { Presence } from "../utils/presence";
import "./presence.css";
import {useClientSettings} from "../../hooks/useClientSettings.ts";

const MAX_SHOWN = 12;

/** The names of everyone who has this project open, in the top right corner. Left of the minimap if there is one. */
export function ConnectedUsers({ presence, besideMinimap }: { presence: Presence; besideMinimap: boolean }) {
    const { clientSettings: { showUsernames } } = useClientSettings();
    
    const users = useSyncExternalStore(presence.subscribe, presence.getUsers);
    if (users.length === 0) return null;

    const hidden = users.slice(MAX_SHOWN);

    return (
        <Panel position="top-right" className={`connected-users ${besideMinimap ? "beside-minimap" : ""}`}>
            <ul aria-label="Connected users">
                {users.slice(0, MAX_SHOWN).map(({ awarenessId, username, color, isYou }) => (
                    <li key={awarenessId} style={{ borderColor: color }} title={isYou ? `${username} (you)` : username}>
                        {showUsernames ? username : (!isYou && <i className="text-body-secondary">hidden</i>)}{isYou && <span className="text-body-secondary"> (you)</span>}
                    </li>
                ))}
                {hidden.length > 0 && (
                    <li title={hidden.map(user => user.username).join(", ")}>+{hidden.length}</li>
                )}
            </ul>
        </Panel>
    );
}
