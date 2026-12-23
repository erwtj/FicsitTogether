import {useStore} from "@xyflow/react";
import type {RecipeNodeData, SloopData} from "../../types.ts";
import {getBuilding, getItem, getRecipe, type Recipe } from "ficlib";
import {useEffect, useMemo, useState } from "react";
import "./SloopModal.tsx.css"
import {Modal, OverlayTrigger, Tooltip } from "react-bootstrap";
import {useYjsMutation} from "../../hooks/useYjsMutation.ts";
import {AddBuildingCard} from "./SloopModalComponents/AddbuildingCard.tsx";
import {BuildingCard} from "./SloopModalComponents/BuildingCard.tsx";
import {roundTo4Decimals} from "../../../utils/throughputUtil.ts";
import {useClientSettings} from "../../../hooks/useClientSettings.ts";
import { QuestionCircle } from "react-bootstrap-icons";

export type SloopModalProps = {
    show: boolean;
    nodeId: string;
    onModalClose: () => void;
}

const NO_SLOOPS: SloopData[] = [];

// Not with JSON, because the properties can be in a different order when they come from the server
const isSame = (a: SloopData[], b: SloopData[]) => a.length === b.length && a.every((data, i) =>
    data.sloopAmount === b[i].sloopAmount && data.overclockPercentage === b[i].overclockPercentage);

export function SloopModal({ show, nodeId, onModalClose }: SloopModalProps) {
    // Undefined when someone deleted the node while this window is open
    const nodeData = useStore(state => state.nodeLookup.get(nodeId)?.data as RecipeNodeData | undefined);
    const recipe = nodeData && getRecipe(nodeData.recipeClassName);

    useEffect(() => {
        if (!recipe) onModalClose();
    }, [recipe, onModalClose]);

    if (!recipe) return null;
    return <SloopModalContent show={show} nodeId={nodeId} onModalClose={onModalClose} nodeData={nodeData} recipe={recipe}/>;
}

function SloopModalContent({ show, nodeId, onModalClose, nodeData, recipe }: SloopModalProps & { nodeData: RecipeNodeData, recipe: Recipe }) {
    const {clientSettings} = useClientSettings();

    const {updateNodeData} = useYjsMutation();

    // Null until something is changed here. Until then, changes made by someone else show up
    const [editedSloopData, setEditedSloopData] = useState<SloopData[] | null>(null);
    const savedSloopData = nodeData.sloopData ?? NO_SLOOPS;
    const allSloopData = editedSloopData ?? savedSloopData;
    const hasChanges = editedSloopData !== null && !isSame(editedSloopData, savedSloopData);

    const building = useMemo(() => getBuilding(recipe.producedIn)!, [recipe.producedIn]);
    const producedItem = useMemo(() => getItem(recipe.output[0].name)!, [recipe.output]);

    const rawFactor = nodeData._rawFactor;

    // Determine if the current sloop data is valid based on the raw factor and the factor mode.
    // If input-driven, we check if the total overclock percentage is less than or equal to the input factor.
    // If output-driven, we check if the total effective percentage is less than or equal to the output factor.
    const [dataIsValid, inputMode] = useMemo(() => {
        if (rawFactor?.inputFactor != 0) {
            const totalPercentage = allSloopData.reduce((sum, data) => sum + data.overclockPercentage, 0);
            return [roundTo4Decimals(totalPercentage) - roundTo4Decimals((rawFactor?.inputFactor ?? 1) * 100) <= 0.000099,'input']
        }
        else if (rawFactor?.outputFactor != 0) {
            const somersloopsNeeded = building.somersloopsNeeded;
            const totalEffectivePercentage = allSloopData.reduce((sum, data) => sum + ((1 + (data.sloopAmount / somersloopsNeeded)) * data.overclockPercentage), 0);
            return [roundTo4Decimals(totalEffectivePercentage) - roundTo4Decimals((rawFactor?.outputFactor ?? 1) * 100) <= 0.000099, 'output']
        }
        else return [true, 'none']
    }, [allSloopData, building.somersloopsNeeded, rawFactor?.inputFactor, rawFactor?.outputFactor]);

    const handleSloopDataChange = (index: number, newSloopData: SloopData) => {
        setEditedSloopData(allSloopData.map((data, i) => i === index ? newSloopData : data));
    }

    const handleRemoveBuildingCard = (index: number) => {
        setEditedSloopData(allSloopData.filter((_, i) => i !== index));
    }

    const handleAddBuilding = () => {
        // Start with a full set of Somersloops, and what is left of the overclock as far as one building can do it.
        // With nothing left it gets 100%, and the total turns red until another building is lowered
        const sloopAmount = building.somersloopsNeeded;
        const isOutput = inputMode === "output";
        const used = allSloopData.reduce((sum, data) =>
            sum + data.overclockPercentage * (isOutput ? 1 + data.sloopAmount / sloopAmount : 1), 0);
        const available = roundTo4Decimals(((isOutput ? rawFactor?.outputFactor : rawFactor?.inputFactor) ?? 1) * 100);
        const left = inputMode === "none" ? 100 : (available - used) / (isOutput ? 2 : 1);
        // Round down, but not because of a floating point error like 34.99999999
        const rounded = Math.floor(Math.min(100, left) * 10000 + 1e-5) / 10000;
        const overclockPercentage = rounded > 0 ? rounded : 100;

        setEditedSloopData([...allSloopData, { sloopAmount, overclockPercentage }]);
    }

    const handleClose = () => {
        onModalClose();
    }

    const handleSubmit = (event: React.SubmitEvent) => {
        event.preventDefault();
        if (!dataIsValid) return;
        if (hasChanges) updateNodeData(nodeId, { sloopData: allSloopData });
        onModalClose();
    }
    
    const openHelp = () => {
        window.dispatchEvent(
            new CustomEvent('openHelpModal', { detail: { openPage: 'somersloop' } })
        );
    }

    return (
        // With unsaved changes, only the buttons close it. Not a stray click next to the window or Escape
        <Modal size="xl" show={show} onHide={handleClose} scrollable className="nokey"
               backdrop={hasChanges ? "static" : true} keyboard={!hasChanges}>
            <Modal.Header closeButton>
                <div className="d-flex align-items-center w-100 me-2">
                    <Modal.Title className="me-2">
                        Configure Somerslooping
                    </Modal.Title>
                    <QuestionCircle className="me-auto help-circle mt-2" role="button" onClick={openHelp}/>
                    {inputMode === "input" && (
                        <span className="text-muted d-flex align-items-center gap-2">
                            <OverlayTrigger
                                placement="left"
                                show={clientSettings.showToolTips ? undefined : false}
                                overlay={<Tooltip id="sloop-tooltip">Overclock</Tooltip>}
                            >
                                <img alt="Overclock"
                                     className="p-0"
                                     src="/media/Clock_speed.webp"
                                     style={{width: 24, height: 24}}
    
                                />
                            </OverlayTrigger>
                            <span>Total overclock:</span>
                            <span className={`fw-bold ${dataIsValid ? "text-success" : "text-danger"}`}>
                                {roundTo4Decimals(allSloopData.reduce((sum, data) => sum + data.overclockPercentage, 0))}
                                <span className="me-1">%</span>
                                <span>{dataIsValid ? "≤" : ">"}</span>
                                <span className="fw-bold ms-1">{roundTo4Decimals((rawFactor?.inputFactor ?? 1) * 100)}</span>
                                <span>%</span>
                            </span>
                        </span>
                    )}
                    {inputMode === "output" && (
                        <span className="text-muted d-flex align-items-center gap-2">
                            <OverlayTrigger
                                placement="left"
                                show={clientSettings.showToolTips ? undefined : false}
                                overlay={<Tooltip id="sloop-tooltip">Effective overclock</Tooltip>}
                            >
                                <img alt="Effective overclock"
                                     className="p-0"
                                     src="/media/AlienOverclocking.webp"
                                     style={{width: 24, height: 24}}
                                />
                            </OverlayTrigger>
                            <span>Total effective overclock:</span>
                            <span className={`fw-bold ${dataIsValid ? "text-success" : "text-danger"}`}>
                                {roundTo4Decimals(allSloopData.reduce((sum, data) => sum + (data.overclockPercentage * (1 + data.sloopAmount/building.somersloopsNeeded)), 0))}
                                <span className="me-1">%</span>
                                <span>{dataIsValid ? "≤" : ">"}</span>
                                <span className="ms-1">{roundTo4Decimals((rawFactor?.outputFactor ?? 1) * 100)}</span>
                                <span>%</span>
                            </span>
                        </span>
                    )}
                </div>
            </Modal.Header>
            <Modal.Body as="form" id="sloop-form" onSubmit={handleSubmit}>
                <div style={{display: 'flex', flexWrap: 'wrap', justifyContent: "center", alignItems: "stretch"}}>
                    {allSloopData.map((item, index) => (
                        <BuildingCard
                            key={index}
                            index={index}
                            building={building}
                            recipe={recipe}
                            producedItem={producedItem}
                            sloopData={item}
                            onSloopDataChange={handleSloopDataChange}
                            onCardRemove={handleRemoveBuildingCard}
                        />
                    ))}
                    <AddBuildingCard onBuildingAdded={handleAddBuilding} autoFocus={allSloopData.length === 0} />
                </div>
            </Modal.Body>
            <Modal.Footer>
                <button type="button" className="btn btn-secondary" onClick={handleClose}>Close</button>
                <OverlayTrigger
                    placement="top"
                    show={!dataIsValid ? undefined : false}
                    overlay={
                        <Tooltip id="save-tooltip">
                            {inputMode === "input"
                                ? `Total overclock exceeds the maximum allowed (${roundTo4Decimals((rawFactor?.inputFactor ?? 1) * 100)}%)`
                                : `Total effective overclock exceeds the maximum allowed (${roundTo4Decimals((rawFactor?.outputFactor ?? 1) * 100)}%)`
                            }
                        </Tooltip>
                    }
                >
                    {/* For some fucking reason span is required for tooltip */}
                    <span>
                        <button
                            type="submit"
                            form="sloop-form"
                            className="btn btn-primary"
                            disabled={!dataIsValid}
                            style={!dataIsValid ? { pointerEvents: 'none' } : undefined}
                        >
                            Save changes
                        </button>
                    </span>
                </OverlayTrigger>
            </Modal.Footer>
        </Modal>
    )

}