import { Handle, type HandleProps, Position } from '@xyflow/react';
import { type Item } from "ficlib";
import React, { useState } from "react";
import {useClientSettings} from "../../hooks/useClientSettings.ts";
import {Overlay, Tooltip } from "react-bootstrap";

export type ItemHandleData = {
    item: Item;
    id: string;
    position: Position;
    type: "source" | "target";
} & HandleProps & React.HTMLAttributes<HTMLDivElement>;

export function ItemHandle({ item, id, position, type, ...rest }: ItemHandleData) {

    const { clientSettings } = useClientSettings()
    // Only create the tooltip while hovering. OverlayTrigger sets up its positioning logic for every handle in
    // the chart, which made up about half of the time needed to render a node
    const [hovered, setHovered] = useState<HTMLElement | null>(null);

    return (
        <>
            <Handle
                type={type}
                position={position}
                id={id}
                item-class={item.className}
                {...rest}
                onMouseEnter={e => setHovered(e.currentTarget)}
                onMouseLeave={() => setHovered(null)}
            >
                <img
                    src={`/media/${item.icon}_256.webp`}
                    alt={item.displayName}
                    className="handleIcon"
                    draggable="false"
                />
            </Handle>
            {clientSettings.showToolTips && hovered && (
                <Overlay show target={hovered} placement={type === "source" ? "bottom" : "top"}>
                    <Tooltip id={`tooltip-${id}`} className={"item-tooltip"}>{item.displayName}</Tooltip>
                </Overlay>
            )}
        </>
    );
}
