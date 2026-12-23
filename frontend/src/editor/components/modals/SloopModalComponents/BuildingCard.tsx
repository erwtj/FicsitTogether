import {type Building, type Recipe, type Item} from "ficlib";
import type {SloopData} from "../../../types.ts";
import { Card, Form, InputGroup, OverlayTrigger, Tooltip } from "react-bootstrap";
import "../SloopModal.tsx.css";
import {useMemo } from "react";
import {cleanThroughputToDisplay, displayDivisor} from "../../../../utils/throughputUtil.ts";
import {NumberInput} from "../../NumberInput.tsx";
import {X} from "react-bootstrap-icons";
import {useClientSettings} from "../../../../hooks/useClientSettings.ts";
const MAX_OVERCLOCK = 250;
const SOMERSLOOPIMAGE = "/media/FactoryGame/Prototype/WAT/UI/Wat_1_256.webp"

export type BuildingCardProps = {
    index: number;
    building: Building;
    recipe: Recipe;
    producedItem: Item;
    sloopData: SloopData;
    onSloopDataChange: (index: number, newSloopData: SloopData) => void;
    onCardRemove: (index: number) => void;
}


export function BuildingCard({ index, building, recipe, producedItem, sloopData, onSloopDataChange, onCardRemove}: BuildingCardProps) {
    const {clientSettings} = useClientSettings();

    const producedPerPercentage = useMemo(() => (recipe.output[0].amount * 60 / recipe.duration) / 100, [recipe]);

    const handleDataChange = (newData: Partial<SloopData>) => {
        onSloopDataChange(index, { ...sloopData, ...newData });
    }

    return (
        <Card key={index} className={`buildingCard text-center`}>
            <button
                type="button"
                onClick={() => onCardRemove(index)}
                className="removeBuildingButton"
                aria-label="Remove building"
            >
                <X size={20} />
            </button>
            <Card.Img className="p-3 inputCardImage center no-drag" src={`/media/${building.icon}_256.webp`} draggable={false}/>
            <Card.Title>
                <h3 className="inputCardTitle">{building.displayName} #{index + 1}</h3>
            </Card.Title>
            <Card.Body>
                <InputGroup className="mb-3 somersloopInput">
                    <InputGroup.Text className="w-25 p-1">
                        <OverlayTrigger
                            placement="left"
                            show={clientSettings.showToolTips ? undefined : false}
                            overlay={<Tooltip id="sloop-tooltip">Somersloop count</Tooltip>}
                        ><img alt="Somersloops" className="w-100 h-100 p-0" src={SOMERSLOOPIMAGE}/>
                        </OverlayTrigger>
                    </InputGroup.Text>
                    <Form.Select
                        aria-label="Somersloop count"
                        value={sloopData.sloopAmount}
                        onChange={
                        (e) => handleDataChange({ sloopAmount: Number(e.target.value)})}
                    >
                        {Array.from({ length: (building.somersloopsNeeded ?? 0) + 1 }, (_, i) => (
                            <option key={i} value={i}>{i}</option>
                        ))}
                    </Form.Select>
                    <InputGroup.Text className="w-25 p-1 justify-content-center">
                        /{building.somersloopsNeeded}
                    </InputGroup.Text>
                </InputGroup>
                <InputGroup className="mb-3 somersloopInput">
                    <InputGroup.Text className="w-25 p-1">
                        <OverlayTrigger
                            placement="left"
                            show={clientSettings.showToolTips ? undefined : false}
                            overlay={<Tooltip id="sloop-tooltip">Items produced</Tooltip>}
                        >
                        <img alt={producedItem.displayName} className="w-100 h-100 p-0" src={`/media/${producedItem.icon}_256.webp`}/>
                        </OverlayTrigger>
                    </InputGroup.Text>
                    <NumberInput
                        live
                        value={cleanThroughputToDisplay(producedItem.className, sloopData.overclockPercentage * producedPerPercentage)}
                        onCommit={(amount) => {
                            const newPercentage = amount * displayDivisor(producedItem.className) / producedPerPercentage;
                            handleDataChange({ overclockPercentage: Math.min(MAX_OVERCLOCK, newPercentage) });
                        }}
                        step="any"
                        min={0}
                        max={cleanThroughputToDisplay(producedItem.className, MAX_OVERCLOCK * producedPerPercentage)}
                        className="form-control w-50"
                        aria-label={`${producedItem.displayName} produced per minute`}
                    />
                    <InputGroup.Text className="w-25 p-1 justify-content-center">
                        p/m
                    </InputGroup.Text>
                </InputGroup>
                <InputGroup className="mb-3 somersloopInput">
                    <InputGroup.Text className="w-25 p-1">
                        <OverlayTrigger
                            placement="left"
                            show={clientSettings.showToolTips ? undefined : false}
                            overlay={<Tooltip id="sloop-tooltip">Overclock</Tooltip>}
                        >
                            <img alt="Overclock" className="w-100 h-100 p-0" src="/media/Clock_speed.webp"/>
                        </OverlayTrigger>
                    </InputGroup.Text>
                    <NumberInput
                        live
                        value={parseFloat(sloopData.overclockPercentage.toFixed(4))}
                        onCommit={(percentage) => handleDataChange({ overclockPercentage: Math.min(MAX_OVERCLOCK, percentage) })}
                        step="any"
                        min={0}
                        max={MAX_OVERCLOCK}
                        className="form-control"
                        aria-label="Overclock percentage"
                    />
                    <InputGroup.Text className="w-25 p-1 justify-content-center">
                        %
                    </InputGroup.Text>
                </InputGroup>
                <InputGroup className="mb-3 somersloopInput">
                    <InputGroup.Text className="w-25 p-1">
                        <OverlayTrigger
                            placement="left"
                            show={clientSettings.showToolTips ? undefined : false}
                            overlay={<Tooltip id="sloop-tooltip">Effective overclock</Tooltip>}
                        >
                            <img alt="Effective overclock" className="w-100 h-100 p-0" src="/media/AlienOverclocking.webp"/>
                        </OverlayTrigger>
                    </InputGroup.Text>
                    <Form.Control
                        value={sloopData.overclockPercentage === 0 ? "" : parseFloat((sloopData.overclockPercentage * (1 + sloopData.sloopAmount/building.somersloopsNeeded)).toFixed(4))}
                        type="number"
                        className="w-50"
                        placeholder="0"
                        aria-label="Effective overclock percentage"
                        disabled
                        readOnly
                    />
                    <InputGroup.Text className="w-25 p-1 justify-content-center">
                        %
                    </InputGroup.Text>
                </InputGroup>
            </Card.Body>
        </Card>
    )
}