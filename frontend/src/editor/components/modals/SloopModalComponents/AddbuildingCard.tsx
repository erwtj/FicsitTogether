import { Card } from "react-bootstrap";
import { Plus } from "react-bootstrap-icons";


export type AddBuildingCardProps = {
    onBuildingAdded: () => void;
    autoFocus: boolean;
}

export function AddBuildingCard({ onBuildingAdded, autoFocus }: AddBuildingCardProps) {
    return (
        <Card
            as="button"
            type="button"
            autoFocus={autoFocus}
            className="buildingCard text-center d-flex align-items-center justify-content-center addBuildingCard"
            onClick={onBuildingAdded}
        >
            <div className="addBuildingCardContent pb-2 d-flex flex-column align-items-center" style={{ color: "#a3a9b3" }}>
                <Plus size={46} color="currentColor"/>
                <span>Add Building</span>
            </div>
        </Card>
    )
}
